# 03 store -- Persistence, migrations 001-091, EF vs SQL, test databases

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01); Core links to [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

Core SDK `v11.0.45-beta`; `SDK:` = `wod-sdk-beta.be/engineering/codebase/wod-sdk-beta-be/src/`. Nothing was
built, run or applied.
Conventions applied: `entity.md`, `entity-contracts.md`, `postgres.md`, `ef-mapping.md`, `ef.md`,
`entity-configuration.md`, `migrations.md`, `bespoke-migrations.md`, `migration-dialects.md`, `test-databases.md`,
`stored-json.md`, `keys.md`, `naming.md`.
Not repeated (cited): A-C1 / B-D8 ([`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L91) pipeline FK principal), A-C2,
A-C3, A-D4, A-D10, A-D11, C-D6, C-MT1/C-MT2.

## Summary

- Verdict: the schema is sound where it is tested (FK rebuilds in 042/090, 088-091 rollbacks), but it carries 91 files of rename history whose side effects nothing checks.
- Top risk 1 (03-2): no file carries `-- @contract`, so all 48 contract files are recorded as `expand`; an older image passes the boot level check on a newer schema and fails at run time.
- Top risk 2 (03-1): `ix_subject_relations_offer` still indexes `offer->>'sourceId'`, a key 052/090 renamed. The listing-by-link lookup uses no index and scans `subject_relations` on every listing resolution.
- Top risk 3 (03-D1/D2): 3 orphan tables, 10 rewrite-record tables and about 15 orphan columns. Pre-032 files and 081's rollback cannot be rerun, and no fingerprint test would catch a rollback that does not restore its apply (03-3).
- EF drift beyond A-C1: none in columns or types. The gaps are model shape (no relationships, `string` jsonb, text enums, wire JSON options) and conventions (03-D3..D5).

## Confirmed defects

### 03-1 (medium) The subject-offer index is keyed on a JSON key no row holds since 052, so the listing-by-link lookup cannot use it

- Status: open at HEAD `0401a774`.
- layer: `B/packages/Module` (Migrations + Subjects)
- where: [`042-drop-containers/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql#L175) builds `ix_subject_relations_offer` on `((offer ->> 'sourceId'), (offer ->> 'externalKey')) WHERE offer IS NOT NULL`.
  - [`052-post-source-json/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/052-post-source-json/Apply.sql#L97-L99) renames the key to `postSourceId`, and [`090-content-source-rename/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L163-L165) renames it to `contentSourceId`. Neither rebuilds the index.
  - The writer stores `contentSourceId` ([`SubjectResolver.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/SubjectResolver.cs#L658)). The reader filters `r.offer->>'contentSourceId'=@source AND r.offer->>'externalKey'=@key` ([`PostgresSubjectRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/PostgresSubjectRepository.cs#L233)), called for every listing post with no binding yet ([`SubjectResolver.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/SubjectResolver.cs#L219)).
- reproduction:
  1. On any store past 052, run `SELECT count(*) FROM scfd.subject_relations WHERE offer->>'sourceId' IS NOT NULL`. It returns 0, so every index entry has a NULL first key.
  2. Run `EXPLAIN` on the query at [`PostgresSubjectRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/PostgresSubjectRepository.cs#L233). It shows a `Seq Scan on subject_relations`: the index expression `offer->>'sourceId'` cannot match the predicate `offer->>'contentSourceId'`.
  3. Cost grows with every listing post, because each ad adds a relation row.
- fix:
  - Drop `ix_subject_relations_offer`.
  - Give `subject_relations` real columns `content_source_id uuid NULL REFERENCES scfd.content_sources(id)` and `external_key varchar(n) NULL`, written by `BindAsync`, with an index on `(content_source_id, external_key) WHERE content_source_id IS NOT NULL`. The link then has a foreign key (`entity.md` § Relationships), and the next JSON key rename cannot orphan the index.
  - Point the lookup at the columns.

### 03-2 (medium) No migration is marked `-- @contract`, so the boot gate lets an older release run on a contracted schema

- Status: open at HEAD `0401a774`; 0 of 48 contract files carry `-- @contract`.
- layer: `B/packages/Module/Migrations` (header markers; the SDK lint could refuse the pattern)
- where:
  - `grep -l '@contract' B/packages/Module/Migrations/*/Apply.sql` finds 0 files.
  - 48 files carry `-- lint-allow: expand-only <reason>` instead. By their own text they are renames, drops or NOT NULL cut-overs "the release that runs it reads only the new names". Examples: 042-048, 049, 051, 054, 061, 062, 067, 069-071, 073, 078, 080-082, 088-090.
  - The runner records a file as `contract` only when `-- @contract` is present ([`SDK:MigrationHeader.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Migrations/Bespoke/MigrationHeader.cs#L5)). `MigrationCompatibility.Survives` returns true for every `expand` ([`MigrationCompatibility.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Migrations/Bespoke/MigrationCompatibility.cs#L84-L90)). `MigrationLevelReport.MayRun` is true for `AheadCompatible` ([`MigrationLevelReport.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Migrations/Bespoke/MigrationLevelReport.cs#L51) · [L102](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Migrations/Bespoke/MigrationLevelReport.cs#L102)).
  - Conventions broken: `bespoke-migrations.md` § Markers ("must mark every contract") and `migrations.md` § Compatibility (the return-to-older-release gate).
- reproduction:
  1. Start with a database at 091.
  2. Boot a deployed image built at level 087. [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.cs#L58-L60) calls `VerifyMigrationLevelsOnStartupAsync`, which reports "newer than the code ... by migrations release survives", and the host starts.
  3. The first registry read queries `scfd.post_publishers` (renamed by 088) and fails with 42P01. `app migrate check` from that image exits 0, so the rollback gate passes it too.
- fix:
  - From now on, mark every contract `-- @contract since=vX.Y` and keep `lint-allow: expand-only` for real expands only. The lint exempts `@contract` files on its own.
  - Add MT-5, which fails a file whose header says `lint-allow: expand-only` without `@contract`.
  - Correct the 48 recorded kinds through the baseline in 03-D1, not by editing applied files.

### 03-3 (low) 081's rollback cannot be rerun, and it restores `post_source_family` with a label 054 never had

- Status: open at HEAD `0401a774`.
- layer: `B/packages/Module/Migrations`
- where: [`081-post-source-shape/Rollback.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/081-post-source-shape/Rollback.sql#L10-L18).
  - The rollback runs an unguarded `CREATE TYPE scfd.post_source_family AS ENUM (... 'tiktok' ...)` (18 labels), then unguarded `ADD COLUMN` statements.
  - Its header says "A rerun finds nothing left to drop" (`:8`).
  - 054 created the type with 17 labels and no `tiktok` ([`054-source-native-enums/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/054-source-native-enums/Apply.sql#L8)).
  - Conventions broken: `bespoke-migrations.md` § Rollback (every file idempotent, real inverse).
- reproduction:
  - Run the raw `081 Rollback.sql` twice. The second run fails with 42710 `type "post_source_family" already exists`.
  - Roll back to 080 and run `SELECT enum_range(NULL::scfd.post_source_family)`. It returns 18 labels, against 17 after the forward 054.
  - A `tik_tok` source then rolls back as family `tiktok`, which 054's rollback CHECK (001's family list) rejects.
  - The full-rollback test ([`MigrationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Migrations/MigrationTests.cs#L109)) runs on empty tables and compares table names only, so it cannot see this.
- fix: fold into the baseline in 03-D1. While 081 stays in the set, do not roll back below 081 on a store that holds TikTok sources, and add MT-1 and MT-2.

## Plausible

### 03-P1 (low) pg_trgm is used unqualified, despite the "never rely on search_path" rule

- where:
  - [`001-baseline/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L13) runs `CREATE EXTENSION IF NOT EXISTS pg_trgm` into whatever schema the migrator's `search_path` names first.
  - Calls are unqualified: `show_trgm` ([`StoreSelfTest.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Store/StoreSelfTest.cs#L27)), `similarity` and `%` ([`Posts/PostgresPostDuplicateRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/PostgresPostDuplicateRepository.cs#L60-L61)), `similarity` and `word_similarity` ([`Subjects/PostgresSubjectReadRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/PostgresSubjectReadRepository.cs#L57-L59), [`PostgresEventMatchRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/PostgresEventMatchRepository.cs#L47-L48)).
  - [`migrations.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/migrations.md#L50) says code "never relies on search_path".
- risk: a Form 1 host whose database already has pg_trgm in another schema (an `extensions` schema), or whose role's `search_path` omits `public`, fails boot at the self-test. If the self-test passed, it would fail at the duplicate and subject queries.
- run: create a database with `CREATE SCHEMA ext; CREATE EXTENSION pg_trgm SCHEMA ext;` and `ALTER ROLE ... SET search_path = "$user"`, then call `MigrateScfdOnStartupAsync`.
- fix: have the self-test resolve the trigram functions (`to_regproc('show_trgm')`) and refuse with a message naming the requirement, and state the requirement in `migrations.md` § Schema. Alternatively, create the extension `WITH SCHEMA` a known schema and qualify the calls.

### 03-P2 (low) The work-claim index does not fit the claim query, and `work_item` is never pruned

- where:
  - The index is `ix_work_item_claim (host_key, lane, priority DESC, due_at) WHERE state='queued'` ([`001-baseline/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L349)).
  - The claim query filters `state='queued' OR (state='running' AND lease_until<=@now)` with no `host_key` predicate, and orders by `priority DESC, due_at, id ... LIMIT 1` ([`WorkClaimer.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkClaimer.cs#L66-L83)).
  - No code deletes from `work_item` or `step_attempts`, and the claim also counts `step_attempts` per row.
- run: `EXPLAIN (ANALYZE)` the claim SQL on a store holding about 10^5 done items, a few queued items and a few expired running items. Look for a sort over the whole bitmap result.
- fix: a partial index `(priority DESC, due_at, id) WHERE state IN ('queued','running')`, or two claim queries, one per state. Retention is in 03-D10.

## Design improvements

### 03-D1 (medium) Squash the set into one baseline

- where: `B/packages/Module/Migrations/` holds 91 pairs and about 8.3k lines of SQL, mostly renames.
- the history itself causes several problems:
  - The pre-032 pairs cannot be rerun: 001-009, 022 and 023 Apply/Rollback, and 025's Rollback use unguarded `CREATE`, `ADD` and `DROP`, against `bespoke-migrations.md` § Rollback and `migrations.md` § Testing (M59).
  - 03-2's 48 unmarked contracts are already recorded in history.
  - 03-3's rollback mismatch.
  - 10 rewrite-record tables stay forever (03-D2).
  - The stale offer index (03-1).
  - Index names follow neither convention: auto-named `*_fkey` constraints that later files reference by name ([`090 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L33) · [L37](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L37)), and checks named after renamed columns (03-D6).
- final shape:
  - A new `001-baseline` equals today's schema, minus the orphans in 03-D2, with correct markers.
  - Existing stores adopt it through the `baseline` verb, or the deploy tool's one-click set reset (`migrations.md` § Lifecycle; Prototype allows it).
  - The rename tests in `MigrationTests` and `MigratedRowReadTests` retire with the files.

### 03-D2 (medium) Orphan tables and columns

Every table and column below was checked by `grep -w` over `B/packages`, `B/sources` and `B/service`; no production code reads or writes it.

- tables:
  - `scfd.enumerations` ([`001 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L439), with FKs to `runs` and `content_sources`) and `scfd.host_policies` ([L118](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L118); only `content_signals*` and `note` remain after 088).
  - `scfd.check_policies` (`:99`). `CheckPolicyEntity` and `ScfdDbContext.CheckPolicies` ([`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L66) · [L79-L80](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L79-L80)) map it, but nothing queries that set. Its key `web-direct` also breaks `keys.md`, and it has no CHECK.
  - The rewrite-record tables, read only by their own rollbacks: `stage_kind_rewrites`, `subject_type_rewrites`, `predicate_key_rewrites`, `stored_name_rewrites`, `nested_name_rewrites`, `copied_listing_rewrites`, `reader_key_rewrites`, `opengraph_key_rewrites`, `publisher_description_fills` and `content_key_rewrites`.
- columns (`001 Apply.sql` line):
  - `api_keys.rotated_from` (:43). It is mapped as `ApiKeyEntity.RotatedFrom`, but nothing reads or writes it.
  - `retention_policies.reading_ttl`, `media_ttl`, `metric_ttl`, `refresh_every`, `is_mandatory` and `delete_request_sla` (:79-84).
  - `runs.cost_usd_billed` (:278), `host_state.window_time_zone` (:368), and `resource_usage.provider_account` and `usd_billed` (:416, :423).
  - `captures.is_logged_out` and `terms_version` (:476-477).
  - `posts.is_verifiable`, `relisted_at` and `alias_of` (:535-538; `alias_of` also has `fk_posts_alias_of` and `ix_posts_alias_of`).
  - `post_links.consent_id` (:606), `link_schedule.check_level` (:642) and `subscriptions.max_staleness` (:735).
- fix: drop them in the 03-D1 baseline, and drop `CheckPolicyEntity` and its DbSet. A future need re-adds a column together with its writer.

### 03-D3 (medium) Persistence entities and the context miss the entity and EF mapping conventions

- layer: `B/packages/Module/Persistence`
- entity shape:
  - `TenantEntity`, `ApiKeyEntity`, `CheckPolicyEntity`, `PipelineEntity`, `ScheduleEntity` and `CatalogRecordEntity` (`Persistence/Entities/*.cs`) are `internal sealed class`.
  - The conventions want a `sealed record` that implements `IEntityWithId<Guid>` with the audit traits for `CreatedAt` and `UpdatedAt` (`entity.md` § Construct, `entity-contracts.md`), and a summary of the form `Represents a {concept} entity.`
  - The architecture tier checks names only (`B/tests/Scfd.Tests.Architecture/Naming/*`).
  - `PipelineEntity.cs:11-12` and `ScheduleEntity.cs:11-12`, and the initializer at `ModuleRegistrationBroker.cs:448`, keep the blank line the dropped `container_id` left.
- relationships (`entity.md` § Relationships): EF models no relationship for `schedules.pipeline_id`, `api_keys.tenant_id`, `api_keys.rotated_from` or `content_source_settings.retention_class`, although each has a DB foreign key. `pipelines.auto_off_run_id` has neither.
  - [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L462-L463) adds a pipeline and its schedules in one `SaveChanges`. Insert order then rests on EF's table-name tie-break (`pipelines` < `schedules`), not on a modeled edge.
  - Fix A-C1 with `HasOne<ContentSourceEntity>()`, using the cross-package exception.
- context (`ef-mapping.md` § Context, Runtime mapping):
  - `ScfdDbContext` derives from `DbContext`, not `AppDbContextBase` ([`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L23-L24)), so it misses the SDK's conventions and `IVersioned` handling, which is also relevant to B-C1.
  - Six entities are mapped inline in `OnModelCreating` (`:79-110`) instead of `IEntityTypeConfiguration` types in `Configurations/`. `ContentSourceCategoryEntityConfiguration{TExternal}.cs` also sits outside `Configurations/`.
  - `:90` repeats a column name the convention already gives.
  - [`ContentSourceSettingsEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/Configurations/ContentSourceSettingsEntityConfiguration.cs#L30-L33) declares index metadata only to mirror the script, while 086 states that EF declares no index.
  - `CheckPolicies` sits in the `Access` region (`:66`).
- fix:
  - Make the six types records with `IEntityWithId<Guid>` and traits.
  - Add one configuration per entity with `HasOne`/`WithMany` and constraint names for every DB foreign key, plus navigations (the ECA-side collection omitted per the exception).
  - Derive from `AppDbContextBase`.

### 03-D4 (medium) jsonb columns are strings serialized with the wire options

- where: [`StoreJson.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/StoreJson.cs#L10) · [L14](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/StoreJson.cs#L14) uses `JsonOptionsConstants.Default`, the wire preset: nulls omitted, dictionary keys as written, no out-of-order metadata.
  - The jsonb properties are `string`: `PipelineEntity.Scope`, `Limits` and `StepOverrides`, `ContentSourceSettingsEntity.CapabilityPolicy` and `ScheduleEntity.StageOptions`. They are mapped only with `HasColumnType("jsonb")` ([`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L95-L97) · [L103](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L103); [`ContentSourceSettingsEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/Configurations/ContentSourceSettingsEntityConfiguration.cs#L39-L41)).
  - `stored-json.md` § Contract says: use `StoredJsonConstants.Default` and never the HTTP options. `ef-mapping.md` § JSON says: pair `HasJsonConversion<T>()` with jsonb.
- note: the stored hashes depend on this serializer ([`ModulePostBroker.Query.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.Query.cs#L52) · [L139](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.Query.cs#L139)), so switching changes stored representation. That is migration work, which Prototype allows.
- fix: type the properties (`PipelineScope`, `PipelineLimits`, `Dictionary<string, StepOverride>`, `CapabilityPolicy`, `StageOptions`) and map them with `HasJsonConversion<T>(StoredJsonConstants.Default)`. Have the raw-SQL writers use `StoredJsonConstants.Default` directly, and remove `StoreJson`.

### 03-D5 (low-medium) Text enums were kept through an enum change

- where: [`088-entity-updates/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/088-entity-updates/Apply.sql#L80-L86) changed `PipelineStatus` and `PipelinePauseReasonType`, but kept `text` with CHECK constraints.
  - `postgres.md` § Enums (M71) says: convert a text enum to a native one when its product next changes that enum.
  - The same pattern holds for `pipelines.ai_mode_type`, `schedules.type` and `mode_type`, `tenants.status` and `content_source_settings.model_processing_mode_type`, all mapped through `ScfdValueConverters.Text` ([`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L92-L94) · [L101-L102](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L101-L102) · [L107](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L107); [`ContentSourceSettingsEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/Configurations/ContentSourceSettingsEntityConfiguration.cs#L35-L37)).
- fix: native types with snake labels, mapped in `ScfdEnumMappings` on the data source and on EF. Keep `ScfdValueConverters.Text` only for the per-source `external_key`, whose enum is open by design.

### 03-D6 (low) Column and constraint names break the Postgres naming rules

- `*_since` (M67): `pipelines.state_since` and `failures_since`, `content_source_settings.state_since`, and `posts.state_since` and `post_links.state_since`. The rule wants `*_at` (`status_updated_at`, `failures_counted_from_at` or a better noun).
- foreign key columns without `_id`: `api_keys.rotated_from`, `posts.alias_of` and `merged_into`, and `subjects.merged_into` (for example `merged_into_post_id`).
- check names left behind by 080's renames: `ck_pipelines_state`, `ck_tenants_state`, `ck_schedules_kind` and `ck_runs_kind`.
- auto-named `*_fkey` constraints that later files reference by name (`discoveries_content_source_id_fkey`, `source_assets_content_source_id_fkey`; `migration-dialects.md` § Schema mapping).
- the `Scfd` prefix on internal types (`ScfdDbContext`, `ScfdEnumMappings`, `ScfdValueConverters`, `ScfdModelCacheKeyFactory`), which `naming.md` § No brand prefix forbids. Public host-facing extensions (`AddScfd`, `MigrateScfdOnStartupAsync`) are the one case worth an explicit convention exception.
- fix: rename in the 03-D1 baseline.

### 03-D7 (low) Column types, defaults and key CHECKs

- unbounded text (M73):
  - `content_source_categories.route` and `external_key` ([`086 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/086-content-source-categories/Apply.sql#L17-L18)). No length rule exists in the validator either, so a route over about 2.7 KB fails the unique index with 54000. A-D10 covers the missing CHECK.
  - `tenants.slug` and `name`, `api_keys.name`, `pipelines.scope_key` and `name`, `schedules.cron` and `time_zone`.
  - `catalog_sources.key` is `text` with a length CHECK, while `content_source_settings.catalog_key` is `varchar(200)` for the same value.
- defaults that hide missing input (`postgres.md` § Schema, Audit):
  - `schedules.time_zone DEFAULT 'Asia/Tashkent'` puts a product's zone in the schema.
  - `catalog_sources.updated_at DEFAULT now()`, `host_state.updated_at DEFAULT now()` and `host_lane.updated_at DEFAULT now()`.
  - The defaults on `pipelines` (`scope`, `is_pinned`, `ai_mode_type`, `limits`, `step_overrides`) and `tenants`.
- keys (`keys.md`): catalog keys are dot-paths (`ocharo.olx_uz`) with no pattern CHECK on either column. Write the path rule down and check it.

### 03-D8 (low) The self-test does not check the server version, and SCFD keeps its own UUID function

- where:
  - [`090 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L51) calls the PostgreSQL 18 built-in `uuidv7()`. On 16 or 17, the run fails at 090 after 001-089 have committed.
  - [`StoreSelfTest.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Store/StoreSelfTest.cs#L13-L21) checks encoding and trigrams but not `server_version_num`, and [`001 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L3) still says "PostgreSQL 16+".
  - [`079-source-asset-uuid-v7/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/079-source-asset-uuid-v7/Apply.sql#L3-L16) keeps `scfd.new_uuid_v7()`, used at [`PostgresContentSourceAssetRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L31) · [L68](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L68). `postgres.md` § Types (M65) forbids an own function and asks for the built-in.
- fix: have `ProbeBeforeMigrationAsync` refuse below 180000. Use `uuidv7()` in the asset repository and drop `scfd.new_uuid_v7()`.

### 03-D9 (low) Two composition routes for categories

- where: production composes categories through the package binding: [`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L29) with `ScfdModelContributions.FromBindings`, fed by `AddOlxContentPackage()` from [`MarketplaceServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceServiceCollectionExtensions.cs#L25).
  - The public `AddScfdContentSourceCategories<TExternal>` ([`ScfdContentSourceCategoryServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdContentSourceCategoryServiceCollectionExtensions.cs#L17)) has no production caller; only 4 test files use it.
  - `FromBindings` runs `Activator.CreateInstance` per binding on every context construction ([`ScfdModelContributions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdModelContributions.cs#L35-L37)).
- fix: keep one route, the package binding. Move the explicit contribution into the test kit, or delete it. Build the contribution set once, in a singleton.

### 03-D10 (low) No retention for append-only tables

- where: [`001 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L699) promises "a maintenance job keeps 30 days" for `link_check_log` and builds `ix_link_check_log_age` for it. No code deletes from `link_check_log`, `link_events`, `work_item`, `step_attempts`, `runs`, `resource_usage` or `subscription_event` (grep `DELETE FROM scfd.` over `B/packages`, `B/service` and `B/sources`).
- fix: a retention worker per append-only table, with the index it reads. Alternatively, drop the index and the promise.

### 03-D11 (low) Test-tier fixtures patch every forward run

- where: `MigrationTests.InitializeAsync` ([`MigrationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Migrations/MigrationTests.cs#L46)) installs an event trigger, `FillPublisherLogos` ([L1211-L1220](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Migrations/MigrationTests.cs#L1211-L1220)). It runs `UPDATE scfd.post_publishers` after every `CREATE TABLE` or `ALTER TABLE` in every test of the tier.
- effect: 085's refusal ([`085 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/085-post-publisher-logo-required/Apply.sql#L7-L16)) never runs, and any other data gap around publishers is masked.
- fix: install the trigger only in the tests that start from an older shape, and add MT-6.

## Doc drift

- 03-DD1 (low) `B/packages/Module/Persistence/persistence.md`:
  - `:9` places `ContentSourceSettingsEntity` in `Entities/` with `001-baseline`. It lives in `Sources/Entities/`, and the table is 090's rename.
  - `:10` names `Sources.Aggregates` (now `Eca.Aggregates`), and says `ScfdDbContext` maps the `OrganizationKey` converter. ECA's [`ContentPublisherEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentPublishers/Configurations/ContentPublisherEntityConfiguration.cs#L24-L27) does.
  - There is no row for `ContentSourceEntity` and `scfd.content_sources` (089).
  - `:18-21` omits `ContentSourceEntity` and `ContentSourceCategoryEntity` from the audit list.
  - `:22-23` says hosts compose categories through `AddScfdContentSourceCategories`, and that `AddScfdListingContentSources` "does it for OLX". It composes through the package binding (03-D9).
- 03-DD2 (low) `B/packages/Module/Migrations/migrations.md`:
  - `:309` points to the dead path `PostPublishers/post-publishers.md`; the live doc is `ContentPublishers/content-publishers.md`.
  - `:16` says `MigrationTests` checks 001, 002, 006, 011-021 and 032; it covers through 091.
  - `:50` says "never rely on search_path" (false for pg_trgm, 03-P1).
  - `:319` repeats the stale composition route from DD1.
  - `:296-297` says check policies "stay for the re-check contract", which nothing reads (03-D2).
- 03-DD3 (low) [`CheckPolicyEntity.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/Entities/CheckPolicyEntity.cs#L3) says "the engine reads the policy". No code reads `check_policies`.

## Missing tests

- MT-1 (Migrations) Schema fingerprint per step. Capture a catalog fingerprint after each forward apply: columns, types, nullability and defaults, `pg_get_constraintdef`, `pg_get_indexdef`, enum labels and function bodies. Then for every N, roll back to N-1, compare with the N-1 fingerprint, re-apply and compare with N. This catches 03-3, and any other inexact rollback, which today's name-only comparison misses ([`MigrationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Migrations/MigrationTests.cs#L109-L135)). Generalizes C-MT1.
- MT-2 (Migrations) Raw reruns for every file outside history (M59): Apply→Apply and Rollback→Rollback, with an explicit exception list (001-009, 022, 023, 025R, 081R) until 03-D1. Only 050, 051, 061, 062 and 090 are rerun raw today. Generalizes C-MT2.
- MT-3 (Migrations) EF model against the migrated catalog:
  - Every mapped property has a column of a compatible store type and nullability.
  - Every model FK matches a `pg_constraint` on principal table and columns (A-MT1 covers FKs; this adds columns and types).
  - Every NOT NULL column without a default on an EF-inserted table is mapped.
- MT-4 (Migrations) Expression and partial indexes match their readers: assert `pg_get_indexdef` names the JSON keys the code queries (03-1), or `EXPLAIN` the listing-by-link and claim queries with `enable_seqscan=off`.
- MT-5 (Unit, no I/O) Header markers: every embedded file whose header has `lint-allow: expand-only` also carries `-- @contract since=` (03-2).
- MT-6 (Migrations) 085 refuses, and names the keys, when a publisher has no logo, without the fixture trigger (03-D11).
- MT-7 (Unit) `StoreSelfTest.Evaluate` refuses a server below 18, once 03-D8 lands, and an unresolved `show_trgm` (03-P1).

## False positives

- FP-1 A-P2, "pipelines may insert before their new source", is likely safe today; not run.
  - Where the model has no edge, EF's command comparer breaks ties by schema and then table name.
  - `content_sources` sorts before `pipelines`, and `pipelines` before `schedules`, so the inserts land in FK order. The settings row follows its source through its modeled FK.
  - This holds by name order, not by modeling (03-D3); A-P2's run still settles it.
- FP-2 `content_source_settings.catalog_key` has no FK to `catalog_sources`. This is by design: no row means "no decision" ([`019 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/019-source-catalog/Apply.sql#L2-L4)).
- FP-3 `captures` has no inbound FK. It is partitioned, and `capture_id` pairs with `captured_at`, checked in code ([`001 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L8-L10)).
- FP-4 `processing_runs.content_source_ids uuid[]` has no FK. Postgres has no array FKs, and the array records a run's frozen selection.
- FP-5 `ck_schedules_kind` admits 7 of the 10 `WorkType` members. [`RegistrationRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationRules.cs#L96) rejects the rest through `PipelineConstants.SchedulableTypes` before any write.
- FP-6 The 037 and 083 rollbacks are `SELECT 1`. They are explicit, documented no-ops, as `bespoke-migrations.md` § Rollback allows.
- FP-7 090 leaves the capture partitions' inherited NOT NULL constraints with `post_source` in their names (`coninhcount = 0` filter, [`090 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L92)). Postgres refuses to rename an inherited constraint, and the names are cosmetic.
- FP-8 `ix_posts_search_terms`' predicate after `posts.state` became `status`. Partial-index predicates follow a column rename, and the query uses `p.status='live'` ([`PostgresPostSearchRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Search/PostgresPostSearchRepository.cs#L148)).
- FP-9 The pipeline FK points at the wrong principal ([`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L91)). This is confirmed and already filed as A-C1 / B-D8, not re-raised. Only the fix shape is added, in 03-D3.

## Checked, nothing found

- Model contributions:
  - dedupe by key and enum, `EnsureConsistent` at registration and model build, and `ContributionSet` as the cache key ([`ScfdModelCacheKeyFactory.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdModelCacheKeyFactory.cs#L10-L11));
  - `SourceOf` and `CategoriesOf`, and the discriminator filter when one source is composed.
- Value conversions:
  - `Text<TEnum>` against every CHECK it writes (`PipelineStatus`, `PipelinePauseReasonType`, `AiModeType`, `ScheduleModeType`, `TenantStatus`, `ModelProcessingModeType`; `WorkType` per FP-5);
  - the native mappings (`platform_instance_type`, `content_source_read_method`, `robots_policy_type`, `content_source_status`) against the type names after 080, 088 and 090;
  - `ReloadTypesAsync` after migrating.
- EF against SQL for all 10 mapped entities: every property maps to a column of compatible type and nullability, and no EF-inserted table has an unmapped NOT NULL column without a default. The only drift is A-C1.
- 042's FK rebuild: every container-scoped FK comes back on its plain key, including composite FKs auto-dropped with the column.
- 090's repointing: discoveries, enumerations, pipelines, post_links and source_assets now reference `content_sources(id)`, added NOT VALID and then validated. The settings keep one unique FK.
- The 088, 089 and 090 rollbacks restore names in order, including Postgres 18 not-null constraint names ([`089 Rollback.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Rollback.sql#L142-L149)).
- Hot-query indexes:
  - runs: active unique, lease, keyset and finished;
  - schedules due (partial; follows `is_enabled`), link_schedule due, and subscription_event cursor, push and post;
  - post_links identity, first_seen, url_key and post; captures link and body_expiry;
  - pipelines identity (covers `content_source_id`), settings unique and catalog_key, api_keys hash, and catalog PK.
  - The exceptions are 03-1 and 03-P2.
- Template clone (`B/tests/Shared/ScfdTestDatabase.cs`):
  - one per-process server and template, built by the real migrator, with a status check;
  - `Pooling=false` and `ALLOW_CONNECTIONS false` before cloning, and uniquely named `CREATE DATABASE ... TEMPLATE`;
  - isolation proven, including a later clone ([`ScfdTestDatabaseTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Store/ScfdTestDatabaseTests.cs#L10-L31));
  - `ScfdTestMigrations` is the single shared list, and `MigrationTests` uses fresh databases, independent of the template.
- Boot: the deployed path is read-only ([`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.cs#L58-L61)), and the self-test's encoding, pg_trgm and Cyrillic checks hold, apart from 03-P1 and 03-D8.
