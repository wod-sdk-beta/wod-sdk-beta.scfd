# Repository layer A -- ECA aggregates, identities, validators

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01); Core links to [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

Core SDK `11.0.45-beta` (source HEAD `fec927be` = release tag); `Core:` paths are in
`wod-sdk-beta.be/engineering/codebase/wod-sdk-beta-be/`. A migration named by number (`089/Apply.sql`) sits in
`B/packages/Module/Migrations/`. Items are the developer's 8-point repository-layer brief, listed in the lead doc.
Cite these findings as `A-C1`, `A-P1` and `A-D1`.

Checked:
- the Aggregates and Persistence sources, csproj files and READMEs
- `B/packages/Module/Sources` (the settings entity, validator, repository and configuration)
- `ScfdDbContext`, `ScfdEnumMappings` and the closed-category mapping
- migrations 001, 006, 042, 049/050, 053/054, 058/059/060, 076-091
- the core `EfRepository` and `AuditInterceptor`
- `f489ffe0` and `8b86dce6`
- the conventions `entity.md`, `validation.md`, `validator.md`, `repository.md`, `sdk-extraction.md` and `lego-grain.md`

Coverage:
- item 1: D1-D8 and D11-D12
- item 3: the table below, plus C1, P1, D4, D9 and D11
- item 4: the matrix below, plus C2, C3, P1, D8 and D10

## Item 3: identity, mutable fields and navigations

| Entity | Must not change (how it is held) | May change | Navigation and FK |
|---|---|---|---|
| `ContentPublisherEntity` | `Id` and `Key` are `init` and checked by `ChangedIdentity` ([`EfContentPublisherRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentPublishers/Repositories/EfContentPublisherRepository.cs#L24-L25)). `CreatedAt` is `set`, but `ApplyChanges` never copies it and `AuditInterceptor` marks it unmodified. | `Name`, `Description`, `LogoFileId`, `IsRegistered`, `UpdatedAt` ([L27-L34](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentPublishers/Repositories/EfContentPublisherRepository.cs#L27-L34)) | `ContentSources` is the inverse of `ContentSourceEntity.ContentPublisherId`. This is correct. |
| `ContentSourceEntity` | `Id`, `Key`, `ContentPublisherId`, `ContentPublisherKey`, `PlatformInstanceType` and `Url` are `init` and checked by [`EfContentSourceRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSources/Repositories/EfContentSourceRepository.cs#L29-L40). `CreatedAt` is the same as above. | `Name`, `ReadMethod`, `IsRegistered`, `UpdatedAt` | `ContentPublisher` maps to the FK on `ContentPublisherId` only, but the DB FK is the composite `(id, key)` (D4). `Categories` is the inverse of the category FK and is ignored when `mapCategories=false`. |
| `ContentSourceCategoryEntity(<T>)` | `Id`, `ContentSourceId` and `ContentSourceKey` are `init`. `External` is `private init`. They are checked by `ChangedIdentity` + `HasSameMember` ([`EfContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSourceCategories/Repositories/EfContentSourceCategoryRepository.cs#L47-L54)) and by `Maps` (closed type equals its key). | `Route`, `UpdatedAt` | `ContentSource` maps to the FK on `ContentSourceId` only, but the DB FK is the composite `(id, key)`, and the key is also the TPH discriminator (D4). |
| `ContentSourceSettingsEntity` | `Id` and `ContentSourceId` are `init` and checked by [`EfContentSourceSettingsRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Repositories/EfContentSourceSettingsRepository.cs#L24-L25). `CreatedAt` is `required set` and is not copied. | `ModelProcessingModeType`, `RobotsPolicyType`, `RetentionClass`, `CapabilityPolicy`, `CatalogKey`, `Status`, `StateSince`, `UpdatedAt` | `ContentSource` is one-to-one and unique, which matches the DB. `ContentSourceEntity` has no `Settings` member, which the cross-package exception allows. **The inbound `PipelineEntity` FK points to the wrong principal (C1).** |

Where the guard is bypassed:
- `ModuleRegistrationBroker` writes ECA rows through the `DbContext` (D9).
- Nothing in EF itself stops a key from changing, because the model declares no alternate key (D4).

## Item 4: validator vs store, mismatch matrix

The validator allows values that the database rejects. These surface as `DbUpdateException` instead of `ValidationError`:
- **Publisher:** a name that differs from another only in case (C2), and a duplicate key.
- **Source:** a duplicate key; a duplicate `(platform, url)`; a `(ContentPublisherId, ContentPublisherKey)` pair that no publisher row holds (composite FK); an unknown publisher.
- **Category:** a duplicate member (immediate unique); duplicate final routes (deferred unique); an id/key pair that does not match (composite FK); duplicates inside one batch (D8).
- **Settings:** non-JSON `CapabilityPolicy`, a `CatalogKey` over 200 characters, an unknown `RetentionClass` (C3), and a duplicate or unknown `ContentSourceId`.

The validator rejects values that the database allows:
- **Source:** a non-HTTP URL, a fragment or credentials, and the legacy `urn:` rows that are already stored (P1); a read method the platform does not declare; a whitespace-only name (the DB check is only `char_length >= 1`).
- **Category:** a route that breaks the pattern. The DB has no check on `route` (D10).
- **Publisher:**
  - tab- or newline-only names and descriptions, which pass `btrim` (it trims spaces only);
  - `LogoFileId = Guid.Empty`;
  - strings with astral characters, because `MaximumLength` counts UTF-16 units while `varchar(n)` counts characters.

  These are benign.

Rules that agree on both sides:
- key length and pattern: 64, with `\A..\z` in code and `^..$` in the DB;
- name lengths 200 and 1000, and the URL limit 2048;
- every enum label set: platform 9, read method 4, robots 2, status 6, model mode 3;
- `NOT NULL` on every mapped column.

## Confirmed defects

### C1. EF maps `pipelines.content_source_id` to the settings row's own id

- **Status:** open at HEAD `0401a774`; also B-D8 and 03-FP9.
- **Where:** [`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L91).
- **What:** `pipeline.HasOne<ContentSourceSettingsEntity>().WithMany().HasForeignKey(row => row.ContentSourceId)`. The principal key is `ContentSourceSettingsEntity.Id`.
  - The DB FK `fk_pipelines_content_source` references `content_sources(id)` ([`090-content-source-rename/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L64-L65)).
  - Since `762edc5a`, a settings row has its own UUIDv7 id ([`090/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L49-L53)), which is never equal to `content_source_id`.
  - `git log -G` shows that `762edc5a` changed `HasOne<PostSourceEntity>` mechanically to `HasOne<ContentSourceSettingsEntity>`.
- **Reproduction:** `db.Model.FindEntityType(typeof(PipelineEntity))!.GetForeignKeys().Single()` returns principal `ContentSourceSettingsEntity`/`Id`.
  - A pipeline whose `ContentSourceId = C` points, as far as EF knows, at a settings row with `Id = C`. No such row ever exists.
  - The model therefore has no edge between a new `ContentSourceEntity` and its new pipelines (runtime risk in P2).
- **Fix:** `pipeline.HasOne<ContentSourceEntity>().WithMany().HasForeignKey(row => row.ContentSourceId).OnDelete(Restrict).HasConstraintName("fk_pipelines_content_source")`.

### C2. Publisher names are unique ignoring case in the store, but ECA does not know

- **Status:** open at HEAD `0401a774`.
- **Where:** [`042-drop-containers/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql#L173) creates `ux_source_groups_name UNIQUE (lower(name))`. It was renamed in 049 and 088 and is still present at HEAD: [`MigrationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Migrations/MigrationTests.cs#L1260-L1261) expects `ux_content_publishers_name`.
- **What:** [`ContentPublisherValidator.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentPublishers/Validators/ContentPublisherValidator.cs#L23-L25) has no such rule, and neither ECA README mentions it.
  - The core `EfRepository.CreateAsync` ([`Core:EfRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Repositories/EfRepository.cs#L59-L69)) does not catch store errors.
  - SCFD's own declare path does guard against it: [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L383-L391) (`FindPublisherAsync`/`HeldBy`). The ECA sync does not.
- **Reproduction:** the store holds `{Key=afisha, Name="Afisha"}`, and a package declares `{Key=afisha_uz, Name="AFISHA"}`.
  - The plan adds the row, and [`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L91) calls `CreateRangeAsync`. The validator passes and the insert raises 23505.
  - A `DbUpdateException` then leaves the startup sync. No `catch` exists in `B/to-extract/eca/packages/Registration`.
  - Renaming a publisher through `UpdateAsync` to a case variant of a held name fails the same way.
- **Fix:** decide who owns the rule.
  - Option one: ECA owns it. Add a `NameTaken` conflict to the sync plan, map 23505 on `ux_content_publishers_name` to `ValidationError`, and document the rule.
  - Option two: drop the SCFD-only index from an ECA table.

### C3. The settings validator lets through values that the settings table rejects

- **Status:** open at HEAD `0401a774`; also B-D2.
- **`CapabilityPolicy`:**
  - The validator has only `NotEmpty` ([`ContentSourceSettingsValidator.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Validators/ContentSourceSettingsValidator.cs#L29-L30)). The column is `jsonb` ([`ContentSourceSettingsEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/Configurations/ContentSourceSettingsEntityConfiguration.cs#L39-L41); [`001-baseline/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L149)).
  - Reproduction: `IContentSourceSettingsRepository.CreateAsync(RepositoryRows.Settings(src) with { CapabilityPolicy = "x" })`. The validator passes, Postgres raises 22P02, and the caller gets `DbUpdateException`.
- **`CatalogKey`:**
  - The validator has no rule (entity [`ContentSourceSettingsEntity.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Entities/ContentSourceSettingsEntity.cs#L32)). The column is `varchar(200)` ([`053-source-string-bounds/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/053-source-string-bounds/Apply.sql#L8)).
  - Reproduction: a key of 201 characters raises 22001.
- **`RetentionClass`:**
  - The validator has only `NotEmpty` (`:26-27`). The column has an FK to `retention_policies(key)` ([`001-baseline/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L159)), and no later migration drops it.
  - Reproduction: `"forever"` raises 23503.
  - The broker's own path treats this as a validation error ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L243-L246); [`RegistrationBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Registration/RegistrationBrokerConformance.cs#L225)). The repository path does not.
- **Impact:** production writers pass constants today ([`ScfdContentPackageSyncHook.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs#L55-L66)), so this is a defect in the repository contract.
- **Fix:**
  - add a JSON-object `Must` for `CapabilityPolicy`;
  - add `CatalogKey.MaximumLength(200)` behind a shared constant;
  - check `RetentionClass` against the seeded set, or document it as checked by the store and map the FK error to `ValidationError`.

## Plausible

### P1. Stored rows that the tightened URL rule rejects can never be updated

- **Status:** unchanged at HEAD `0401a774`; the run still settles it.
- **Where:**
  - [`081-post-source-shape/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/081-post-source-shape/Apply.sql#L76-L80) wrote retired rows with `url = 'urn:scfd:legacy-source:{id}'`.
  - [`089-content-sources/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L55-L61) copied every post source into `content_sources`.
  - [`ContentSourceValidator.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSources/Validators/ContentSourceValidator.cs#L38-L43), tightened to HTTP(S) only with no fragment or credentials in `f489ffe0`, runs on every update ([`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L105)), even though `Url` cannot change.
- **Effect:**
  - Today these rows are unregistered (081 set `is_declared=false`), so [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L63) never retires them.
  - Any rename, restore or deregistration of such a row fails. So does any change to a row stored under the earlier rule, which allowed any absolute URI.
  - The sync stops at its first failing row ([`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L75-L79)).
- **Run to confirm:** `SELECT key, url, is_registered FROM scfd.content_sources WHERE url !~ '^https?://' OR url ~ '#' OR url ~ '^[a-z]+://[^/]*@';` on production, then call `UpdateAsync` on one of the rows.
- **Fix:** validate the fields that cannot change only on create (a create rule set), or migrate or retire the legacy rows explicitly.

### P2. Insert order between a new source and its pipelines is not guaranteed

- **Where:** [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L211-L241) adds the settings, `ContentSourceEntity` graph, and [`ContentSourceSectionRegistration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ContentSourceSectionRegistration.cs#L71) adds the pipelines, in one `SaveChanges`.
- **Effect:** with no modelled edge (C1), EF only breaks the tie. Pipelines inserted first would fail `fk_pipelines_content_source`, which is not deferrable.
- **Run to confirm:** with SQL logging, declare a source whose adapter has passive sections. Read the order of the INSERTs, and repeat with several sections and sources.

### P3. URL normalisation against the raw-text unique address

- **Where:**
  - The converter writes `Url.AbsoluteUri` ([`ContentSourceEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSources/Configurations/ContentSourceEntityConfiguration.cs#L49)), which lowercases the host and percent-encodes.
  - Migrated rows keep raw text ([`081/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/081-post-source-shape/Apply.sql#L69): `'https://' || handle || '/'`).
  - `ux_content_sources_address` ([`089/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L44)) and `IsAddressTakenAsync` ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L296)) compare raw text.
- **Effect:** a declared `https://afisha.uz/` and a stored `https://Afisha.uz/` could both stand. A stored URL that `new Uri(text, UriKind.Absolute)` cannot parse would also throw on every `GetAllAsync`.
- **Run to confirm:** read every `content_sources.url` and compare it with `new Uri(url).AbsoluteUri`, catching parse failures.

### P4. Timestamps in a host without `AuditInterceptor`

- **Where:**
  - `AddEcaPersistence` neither registers nor requires the interceptor ([`EcaPersistenceServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/EcaPersistenceServiceCollectionExtensions.cs#L21-L33)), and the Persistence README does not mention it.
  - The category constructor leaves `CreatedAt` and `UpdatedAt` at their defaults ([`ContentSourceCategoryEntity{TExternal}.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentSourceCategories/Entities/ContentSourceCategoryEntity%7BTExternal%7D.cs#L24-L32)).
  - No validator rejects a default timestamp.
- **Effect:** a second ECA host would write 0001-01-01 or `-infinity`, and "oldest first" would fall back to id order. SCFD is not affected, because it registers the interceptor at [`ScfdModuleServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdModuleServiceCollectionExtensions.cs#L53).
- **Run to confirm:** a test host without the interceptor that creates through the constructor.

## Design improvements

### D1. Validators sit in Persistence (internal), not beside their entities

- **Where:** `B/to-extract/eca/packages/Aggregates/*.csproj:5`. Convention `validation.md` § Placement (line 24) says to "ship a validator with every entity, beside it in the entity's aggregates package".
- **Blocker:** core's `IValidator<T>` is only in the framework-bound `WoD.Sdk.Beta.Be`, and the isolation of Aggregates forbids FluentValidation.
- **Fix:** core ships a framework-free validation package. Then move the three validators and `KeyValidationExtensions` into Aggregates.

### D2. SCFD holds ECA's store contract

- **What SCFD holds:**
  - the DDL for the ECA tables (086-091);
  - the native enum mapping for `PlatformInstanceType` and `ContentSourceReadMethod` ([`ScfdEnumMappings.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdEnumMappings.cs#L26-L40));
  - the closed-category mapping: `ContentSourceCategoryEntityConfiguration{TExternal}.cs`, `ContentSourceCategoryContribution{TExternal}.cs`, `ScfdModelContributions.cs`, `ScfdModelCacheKeyFactory.cs`.
- **SCFD leaks into ECA's docs:** the Persistence README names SCFD migration 091, SCFD's tests and SCFD's settings ([`README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L20) · [L25](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L25) · [L29](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L29)).
- **Effect on a second host:**
  - enums are stored as integers;
  - the route unique is immediate, so the swaps `UpdateRangeAsync` promises fail;
  - it must re-implement the closed mapping and the model cache key.
- **Fix:**
  - move the generic closed-type mapping, contribution, consistency check and cache-key factory into ECA Persistence;
  - have ECA own a migration set or schema contract, with a conformance test;
  - write the ECA README without naming SCFD.

### D3. `EfContentRepository<TEntity>` belongs in core

- **Where:** [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L14).
- **What:** it is a public, generic base for detached reads and identity-guarded updates. SCFD also uses it for an SCFD entity (`EfContentSourceSettingsRepository`).
- **Fix:** by belonging, per `sdk-extraction.md`, it moves to core's Data.EntityFrameworkCore beside `EfRepository`. "Content" in its name is misleading.

### D4. Model the composite FKs the store declares

- **Where:** [`ContentSourceEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSources/Configurations/ContentSourceEntityConfiguration.cs#L51-L57) and [`ContentSourceCategoryEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSourceCategories/Configurations/ContentSourceCategoryEntityConfiguration.cs#L35-L41). They use the DB constraint names but map one column, while the DB FKs are on `(id, key)` ([`089/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L47-L48) · [L100-L102](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L100-L102)).
- **Fix:** `HasPrincipalKey(p => new { p.Id, p.Key }).HasForeignKey(s => new { s.ContentPublisherId, s.ContentPublisherKey })`, and the same for categories. The alternate keys `ux_*_id_key` already exist.
- **What it gains:** EF would then also refuse a change to `Key` on a tracked row. That closes the `Entry().CurrentValues.SetValues` path, which today would cascade through `ON UPDATE CASCADE`.
- **Check first:** build the model to confirm `ContentSourceKey` can be both an FK part and the discriminator.

### D5. Cross-family cycle between Platforms and ECA

- **Where:** [`PlatformInstanceType.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/platforms/packages/Abstractions/Enums/PlatformInstanceType.cs#L1) uses ECA's `ContentSourceReadMethod`, and the Platforms csproj references `Eca.Domain`. Meanwhile `Eca.Abstractions` references Platforms.
- **Effect:** releases must interleave: `Eca.Domain`, then Platforms, then `Eca.Abstractions`.
- **Fix:** move `ContentSourceReadMethod` into Platforms, or move the read-method map into ECA.

### D6. Persistence pulls in ASP.NET Core

- **Where:** Persistence references the whole `WoD.Sdk.Beta.Be`, which brings ASP.NET Core (`B/to-extract/eca/packages/Persistence/*.csproj:15`; the OpenApi generator is removed at `:19-24`).
- **Gap:** [`Directory.Build.targets`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L76-L77) checks only direct `FrameworkReference`s, so this passes.
- **Fix:** a core `Data.EntityFrameworkCore` package.

### D7. `IsRegistered` is host state on shared ECA rows

- **Where:** [`ContentPublisherEntity.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentPublishers/Entities/ContentPublisherEntity.cs#L26-L27), [`ContentSourceEntity.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentSources/Entities/ContentSourceEntity.cs#L42-L43) ("registered in this host").
- **Effect:** two hosts on one store would fight over it.
- **Fix:** keep registration state in host-owned rows, or document "one host per store".

### D8. Constraints that only the store enforces surface as exceptions

- **What:** `BatchError` only checks for repeated ids ([`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L148-L160)).
- **Fix:** pre-check the unique tuples inside a batch (key, address, member, route), and map 23505/23503 to `ValidationError` by constraint name.

### D9. A test-only declare path writes ECA rows past the validators and the identity guard

- **Correction (lead doc):** the path is not test-only. Both provisioners declare through it in production
  ([`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L55),
  [`MarketplaceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L244)); see B-P3 and C-C1.
- **Where:**
  - [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L211-L241) adds the source graph through `db`.
  - `:282-289` changes the tracked `source.Name`, `ReadMethod` and `IsRegistered`.
- **Effect:** for example, it accepts Instagram with `Page`, which the repository rejects ([`ContentSourceRepositoryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/ContentSourceRepositoryTests.cs#L51-L52)).
- **Callers:** only `B/tests/Shared/ModuleSourceDeclarer.cs`.
- **Fix:** route it through the repositories or move it into the test kit. Sibling B covers the write-safety side.

### D10. The store is weaker than the validators

- **Where:**
  - `content_source_categories.route` and `external_key` have no CHECK ([`086/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/086-content-source-categories/Apply.sql#L17-L18)).
  - `content_sources.name` checks only `char_length >= 1` ([`089/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L46)), while publishers check `btrim(name) <> ''` ([`058/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/058-declared-flag/Apply.sql#L18)).
- **Effect:** raw-SQL writers can store rows that the validators reject.
- **Fix:** add a CHECK for the route pattern, and `btrim(name) <> ''` on sources.

### D11. Small inconsistencies

- The settings entity's `CreatedAt` is `required` ([`ContentSourceSettingsEntity.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Entities/ContentSourceSettingsEntity.cs#L41)), while the ECA entities' `CreatedAt` is optional.
- The configuration's summary says "Configures the content source entity" ([`ContentSourceSettingsEntityConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/Configurations/ContentSourceSettingsEntityConfiguration.cs#L8)), but it configures the settings entity.

### D12. One external enum belongs to exactly one source

- **Where:** [`ScfdModelContributions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdModelContributions.cs#L15-L29), together with one TPH discriminator per closed type.
- **Effect:** two sources that share an enum (for example, OLX in two countries) cannot both be mapped.
- **Fix:** record this as a deliberate limit, or key the closed type by `(enum, source)`.

## False positives

1. **No trailing-newline hole in key patterns:** `KeyConstants.SnakeCasePattern` is `\A..\z` (core tag 11.0.45), and `RoutePattern` ends in `\z`.
2. **Read-method rule against migrated data:** 081 set read methods (`site`→`sitemap`, `instagram`/`api`→`api`, otherwise `page`) that every platform's declared list allows.
3. **Enum label parity:** all 9 platform, 4 read-method, 2 robots, 6 status and 3 model-mode members match the DB labels and CHECKs. Note that no test guards this.
4. **`CreatedAt` is settable on the entities:** no supported path writes it. `ApplyChanges` skips it, and `AuditInterceptor` sets it to unmodified on update.
5. **Record cycle between source and publisher:** `Equals`, `GetHashCode` and `ToString` do not recurse, because the collections compare by reference and print as a type name.
6. **No `Settings` member on `ContentSourceEntity`:** the `entity.md` cross-package exception allows this.
7. **`External { private init; }`:** EF materialises through the private init. `with` cannot change it outside the type, and `HasSameMember` guards updates.
8. **`ON UPDATE CASCADE` on the composite FKs while code treats keys as immutable:** the cascade serves migration-time key rewrites (089).
9. **No CHECK on `content_sources.content_publisher_key`:** it is bounded by the FK to `content_publishers(id, key)`, which has a CHECK.
10. **The sync compares URLs with `Uri ==` (fragment and credentials ignored), while the repository compares `AbsoluteUri`:** this cannot diverge, because the validator forbids fragments and credentials.

## Missing tests (items 1, 3 and 4)

1. **EF model against `pg_constraint`:** for every mapped FK, check the principal table and columns. This would catch C1 and the composite mismatch in D4.
2. **Enum labels against `pg_enum` and CHECKs:** for `PlatformInstanceType`, `ContentSourceReadMethod`, `RobotsPolicyType`, `ContentSourceStatus` and `ModelProcessingModeType`.
3. **Validator against store, table-driven through each repository, at the boundaries:**
   - lengths 200/201, 1000/1001, 2048/2049;
   - whitespace-only and tab-only strings, astral characters, a key with a trailing `\n`;
   - non-JSON `CapabilityPolicy`, `CatalogKey` of 201 characters, unknown `RetentionClass`;
   - a case-variant publisher name.

   Each case asserts `ValidationError` versus a store error (C2, C3, D8).
4. **Unit tests for the three ECA validators inside the ECA family:** `B/to-extract/eca/tests` has no Persistence project, so today SCFD's integration tests cover them only indirectly.
5. **Legacy data:** update or deregister a stored `urn:scfd:legacy-source:*` row, and a row whose URL is not normalised (P1, P3).
6. **`CreatedAt` survives an update:** this exists only for sources. Add it for publishers, categories and settings, and add publishers with an unknown id.
7. **Sync conflict for publisher names:** the ECA publisher sync meets a stored publisher whose name differs only in case (C2).
8. **Declare a source together with passive-section pipelines:** assert the insert order or that it succeeds (P2).
9. **An ECA host without `AuditInterceptor`:** creates through the category constructor (P4).
10. **Architecture test that validators sit beside their entities:** fails today (D1).
