# Migrations/

The embedded `scfd` migration set has one `NNN-name/{Apply,Rollback}.sql` pair per change. Local startup applies
pending migrations. Deployed hosts verify the schema after the migration job. Never edit an applied pair.
A change takes the next free number. Source readers add no schema.

- Pending files up to the next one headed `-- @no-transaction`, which `CREATE INDEX CONCURRENTLY` needs, commit together
  in one transaction and hold their locks until then; a headed file runs alone and bare. Either way every statement can
  run again, so a rerun after an interrupted run finishes the rest.
- The EF context (`Persistence/ScfdDbContext`) maps over the SQL in the same schema and never creates it.
- A member of a stored type takes a new name in this order: a migration that rewrites every jsonb column that holds it (`106`),
  then its line in `tests/Scfd.Tests.Architecture/Persistence/Snapshots/stored-members.txt`, whose test fails until both are done.

## Guarded 037 repair

Follow [Upgrade a legacy database](../../../../../deployment/deployment.md#upgrade-a-legacy-database) before
normal migration. The preparation command accepts one complete SCFD or former Harvest journal through at least
037. The only supported checksum change is the comment in `037-drop-post-verdict`.

| SHA-256 | Exact value |
|---|---|
| Recorded before the comment edit | `94868a8ecf2a667f7cb121c7137779be85b8543942b48ff1be826e7ce44a7f8c` |
| Pinned in the new image | `adabf1104b29fcb33593acae7c304a45944379dcdf6b03acc1f9f646e3fd86fa` |

With explicit `--repair-037`, the SDK rechecks the journal under lock and commits the checksum and audit event
together. The SQL for 037 never runs again. Any other drift stops preparation. Keep applied SQL and journal
rows intact and avoid a general checksum repair.

## Tests

- `Scfd.Tests.Migrations` applies the set to a fresh database, checks it is idempotent, rolls it back and applies it
  again, checks the shapes the lanes rely on, and runs the be sdk lint on every file after 010. The lint wants a file
  to expand only, unless the file says why (`-- lint-allow: <rule> <reason>`), and lock-safe changes on existing tables.
  A file after 091 that drops, renames or narrows carries `-- @contract since=vX.Y.Z`, the first release that no longer
  reads what it removes: the migrator records it, and an older release refuses to start on that schema. `lint-allow`
  alone would record the file as harmless to every release.
- `SchemaFingerprintTests` holds the schema the last migration leaves as text (`Snapshots/schema.txt`), and
  `SchemaRollbackTests` rolls each migration back and applies it again over standing rows, holding what does not come
  back (`Snapshots/rollbacks.txt`). Both files are renewed from `scfd.backend-services`, and their diff reviewed:
  `SCFD_WRITE_SCHEMA=1 dotnet test tests/Scfd.Tests.Migrations --filter "FullyQualifiedName~Migrations.Schema"`.
  - The standing rows are `Seeds/rows-at-108.sql`; later migrations apply over them. A table added after `108` gets its
    rows in a seed of its own, applied after its migration, or its rollback is listed as reshaping an empty table.
- `EfModelCatalogTests` compares the EF model's columns, types, nullability, keys and index names with the catalog. A
  difference that stands is listed in the test with why it loses and refuses nothing.
- `MigrationTests` checks single migrations: the schema and rows each leaves, and what its rollback restores.
- `MigratedRowReadTests` migrates rows in the shape `066` left them to the latest schema, reads them back through the
  app's own brokers and repositories, then rolls back to that shape.
  - Rows are written by the app at the latest schema; after the rollback to `066` they take the old column names, keys
    and values, each boolean set away from its default so a lost one shows.
  - A renamed column the app has no read of is checked by SQL instead.
  - The `070` to `072` test goes back to `069` over rows that hold every name the three rewrite.
  - Post search: the source's catalog entry gates the keyword query and the page of evidence; the test turns the entry
    on for the two reads and off again.
  - The reads that claim work write, so they follow the rollback check.
- `StoredMemberNameTests` writes each document `106` renames once, with a renamed key as `old|new`: the store at 105 takes the
  old names, a second one both. It also fails when a jsonb column of the schema has no entry in the stored member snapshot.
- `074`/`075` fixtures: the nodes are those the Telegram and Instagram readers return today; an Instagram announcement
  is a schema.org event whose evidence `074` renamed.
  - The decoy envelope holds the keys' old names where the migration looks for none: another source schema and another
    node of the extras.
  - The path walk lists every json and jsonb column of the `scfd` schema as `table.column:path`, each distinct path
    once, an array index reading as `N`.
  - The results seed saves a rental-terms result of a link's capture, the saved reading's result with its copy of the
    reading's listing, and another processor's result with such keys under their old names, which no migration renames.
- `076`: the test fixture's `DescribeNewPublishers` trigger gives each publisher an older migration files from a source
  a description, so the forward run reaches `076` with no NULL left on an undeclared key; it works before the table exists.
- `085`: `FillPublisherLogos` gives each publisher a logo after a table is created or altered, since a rollback below
  `077` drops the logos and `085` stops without them. It writes `scfd.post_publishers` alone, which `088` renames away,
  so no later migration runs under it; the guard's own test goes without it.
- `040`: an exact kebab-case reason in a table's `error` column becomes its camelCase form, a message that only holds
  one and a missing error stay, and the rollback restores the kebab-case reasons.
- `080` test fixtures: the eval tables are the AI module's own, cut to the columns the migration reads; host-case is a
  use case SCFD does not own.
- Foreign keys dropped in the forward-run fixtures: a row written twice in the migration transaction has its foreign
  key checked again, so the two such keys go; replica mode skips the others, so a pipeline needs no post source and an
  event no subscription.
- Table-name helpers read `table_name` as `ScfdTablesAsync` names it: `scfd.`-qualified from `032` on, `harvest_`-named
  in `public` below it.

## Schema

- SCFD's tables live in the Postgres schema `scfd` under plain names: `scfd.subscriptions`, `scfd.posts`, and
  `scfd.captures` with its partitions (`scfd.captures_default`, `scfd.captures_y2026m11`). The identity sequences and the
  functions moved too (`scfd.ensure_capture_partitions`, `scfd.search_terms`). Code and SQL name every SCFD object
  schema-qualified; `pg_trgm`'s go unqualified, so `search_path` must reach its schema. Decided 2026-11-28; migration
  `032-scfd-schema` made the move.
- Why: SCFD can be embedded in a product's own database (Form 1), and REMI shares SCFD's Postgres. `harvest_` is the
  package's old code name and only told SCFD's tables apart inside `public`; a schema keeps SCFD apart in a shared
  database.
- Constraint and index names are plain too: 032 moved them with their tables, and `033-scfd-object-names` took the
  prefix out (`pk_harvest_runs` → `pk_runs`, `ux_harvest_runs_active` → `ux_runs_active`, Postgres's own
  `harvest_captures_default_pkey` → `captures_default_pkey`). A new constraint or index takes a plain name.
- The set is `scfd` (`ScfdModuleConstants.MigrationSetName`), renamed from `harvest` through the be sdk's
  `RenamedFrom`. Its first locked run moves `public.harvest_migration_history` and its `_events` table to
  `public.scfd_migration_history{,_events}` and keeps every row. The set's own advisory lock and the module's keyed
  data source follow the name; the scheduler takes the advisory lock `scfd:scheduler`.
- The AI module's records name a post by the eval subject `scfd:post:{id}@{revision}` and the reprocessing label by
  `scfd:current-answer`; `034-scfd-ai-subjects` converted the stored `harvest:` ones.
- The pipeline stages read `post_preview_capture`, `post_follow_up_capture` and `post_content_processing` in
  `scfd.schedules.kind` and `scfd.runs.kind` (wire `postPreviewCapture`, `postFollowUpCapture`, `postContentProcessing`,
  C# `WorkType` members of the same names); `035-stage-names` converted the stored `discover`, `harvest` and `process`
  rows, the kind checks, and the kind and plan keys a run froze in `scfd.runs.frozen`. Its rollback restores them.
- A rental-terms call names its capture by the AI subject `scfd:capture:{id}`, and an Uzexpocentre calendar row keeps the
  external key `{calendar url}#row-{hash}`; `036-scfd-data-keys` converted the stored capture subjects with the old
  `harvest` prefix (`ai.ai_inferences`, `ai.ai_eval_items`) and the row keys with the old `harvest` fragment in
  `scfd.post_links` (`external_key`,
  `origin_key`), `scfd.discoveries.external_key`, and the copies the listing lookup and a queued link check read
  (`scfd.subject_relations.offer`, `scfd.work_item.payload`). The replace is one to one, so no unique index collides.
  The delivered event history and the stored post documents keep the schema.org `@id` they were read with. Its rollback
  restores the old text.
- A post carries no relevance verdict (decided 2026-11-30): `037-drop-post-verdict` removed the `classification` key
  wherever a stored post kept it — `scfd.posts.base` and `field_prov`, `scfd.link_readings.fields` and `tier_map`, each
  delivered snapshot in `scfd.subscription_event.payload` (its `base`, the base's `fieldSources` and its own
  `fieldSources`), and the field name in `scfd.post_revisions.changed`. A verdict kind that was an `extract-event` format
  became the base's `eventKind` (written as `formatType` since the enum-member rename); a kind copied from the subject type went with the verdict. Its
  rollback is a documented no-op: a verdict depended on the wanted pairs the host had, so nothing can restore it.
- A post's processing passes reach `scfd.processing_results` through the post's links: `038-processing-results-link`
  builds `scfd.ix_processing_results_link` on `link_id` concurrently (`-- @no-transaction`). Its rollback drops the index
  and keeps the results; a rollback runs in one transaction, so it drops it plainly, not concurrently.
- A discovery counts its failed detail fetches in a row in `scfd.discoveries.detail_attempts` (`039-discovery-attempts`;
  existing rows start at 0). Each failure waits 5 min × 2^(n-1), capped at 24 h; the 8th parks the discovery: it stays
  `failed` with `next_detail_at` `infinity` (the column is NOT NULL, and the console reads it), so no seed selects it until
  a catalog shows its listing changed. A capture or a gone finding resets the count (`Engine/PostgresDiscoveryRepository`). Its rollback
  drops the column and makes a parked discovery due again, since older code never parks.
- SCFD holds one shared pool and no containers (v0.4): `042-drop-containers` drops `scfd.containers` and every `container_id` column and rebuilds the keys and indexes
  that named it (`ix_link_events_container` is now `ix_link_events_at`, `ix_subscriptions_selectors` is gone). Its Apply stops when `scfd.containers` holds more than one row;
  its Rollback re-creates one container for the oldest tenant and refills every column (Residency and ExternalRef as NULL, `embeddings_enabled` false).
- `043-drop-source-scopes` drops `scfd.source_scopes`, which no code read or wrote. Its Rollback re-creates the table
  empty, with its keys and route index.
- A source is named by its family and handle alone: `044-drop-source-external-ref` drops `scfd.sources.external_ref`,
  which no code read back. Its Rollback adds the column empty; the reader and profile keys it held are gone.
- A source stores its model processing as a mode only: `045-drop-source-ai-allowed` drops `scfd.sources.ai_allowed`,
  unread since `016`; `isAiAllowed` on the wire is the mode not being `off`. Its Rollback refills the column, true for `auto`.
- A source group is named by its `name` alone: `046-drop-group-short-name` drops `scfd.source_groups.short_name` and
  its check. Its Rollback adds both back with the column empty; the short names it held are gone.
- A source states no coverage, completeness or consent: `047-drop-source-coverage-completeness-consent` drops
  `scfd.sources.coverage`, `completeness` and `consent_basis`, so a filtered source's pipeline needs no scope. Its
  Rollback adds them back as `whole`, `none` and `none`; what they held is gone.
- A source has no pool sharing flag: `048-drop-source-pool-shareable` drops `scfd.sources.pool_shareable`, unread since
  `042` left one pool every tenant reads. Its Rollback adds it back, false for the rows that stand and true by default.
- A source group is a post publisher: `049-post-publishers` renames `scfd.source_groups` to `scfd.post_publishers`,
  `scfd.sources.group_id` to `post_publisher_id`, and their constraints and indexes. It rewrites the stored JSON the code
  reads back: a selector ref's `groupId` is `postPublisherId`, the context key `sourceGroup` is `postPublisher`, and a
  search snapshot's publisher filters take the new names. A duplicate group's `groupId` is another thing and stays. Its
  Rollback restores the old names.
- Every post publisher has a `key`, a slug unique among publishers (`050-post-publisher-key`, `ux_post_publishers_key`).
  Its Apply takes the `catalog_key` of the publisher's sources without `ocharo.` or `marketplace.` (the key most sources
  carry, then the oldest source's), else a slug of the name (`publisher` when empty), and numbers a taken one `-2` and on:
  catalog keys claim first, by source count, then age. `sources.catalog_key` stays. Its Rollback drops the column.
- A source is a post source: `051-post-sources` renames `scfd.sources` to `scfd.post_sources`, the `source_id` of
  `scfd.captures`, `discoveries`, `enumerations`, `pipelines`, `post_links` and `source_assets` to `post_source_id`,
  `scfd.processing_runs.source_ids` to `post_source_ids`, and their constraints and indexes. `scfd.source_assets` and
  `scfd.catalog_sources` keep their names, and stored JSON keeps its keys (`sourceId`). Its Rollback restores the old names.
- The stored JSON says post source too: `052-post-source-json` renames a selector's `sources` key to `postSources`, a ref's
  `sourceId` to `postSourceId` and the context key `sourceChannel` to `postSourceChannel`, the match clauses `sources` and
  `no-source` to `postSources` and `no-post-source`, the links of a delivered event, `source` and
  `pipeline.sourceId` in `scfd.runs.frozen`, a search snapshot's source filters and a subject relation's offer. The context
  key `sourceName`, `fieldSources`, `sourceTags` and the adapter's `sourceUrl` stay. Its Rollback restores the old names.
- The source layer bounds its strings (`053-source-string-bounds`): `scfd.post_sources.handle` `varchar(255)`,
  `display_name` and `catalog_key` `varchar(200)`; `scfd.post_publishers.name` `varchar(200)` and `description`
  `varchar(1000)`; `key` was `varchar(64)` already. Both tables are small, so the rewrite is lint-allowed. Its Rollback
  makes them `text` again.
- The post source vocabularies are native enums (`054-source-native-enums`): `family`, `posture`, `permission`,
  `robots_policy` and `state` take the types `scfd.post_source_{column}`, whose labels are the stored text; their CHECK
  constraints went. `Persistence/ScfdEnumMappings` maps them on the module's data source and on EF, and
  `MigrateScfdOnStartupAsync` reloads the data source's types. SQL casts `::text` to read one as a string, to order by
  its label or to compare it with a text parameter. Its Rollback restores `text` and the checks and drops the types.
- Every post source has a publisher (`055-post-source-publisher-required`): `scfd.post_sources.post_publisher_id` is
  NOT NULL. Its Apply files a source without one under its site's publisher, name the handle (cut to 200) and key the
  handle's slug (`mstar.uz` → `mstar-uz`, `tg:anons` → `tg-anons`): the key's holder, else the name's, else a new one; a
  handle with no a–z or 0–9 takes `publisher`, `publisher-2` and on. It writes the publisher into the runs' frozen
  settings too. Its Rollback drops NOT NULL and keeps the publishers.
- A writer of a post source states every value (`056-drop-post-source-defaults`): `scfd.post_sources` has no default on
  `permission`, `robots_policy`, `authority`, `retention_class`, `capability_policy`, `state` or `model_processing`, and
  no `created_by`, which no code wrote. Its Rollback restores the defaults and adds the column empty.
- A publisher and a post source keep their update time (`057-update-times`): `scfd.post_publishers.updated_at` and
  `scfd.post_sources.updated_at`, nullable, with no trigger and no actor column. The be sdk's `AuditInterceptor` on
  `ScfdDbContext` stamps it on every save, an insert included, and every SQL UPDATE of the two tables sets it. Its
  Rollback drops both columns.
- A publisher and a post source say whether they were declared (`058-declared-flag`): `is_declared` is NOT NULL with
  no default on `scfd.post_publishers` and `scfd.post_sources`, true for every row that stood; every writer states true,
  and nothing reads or changes it yet. A publisher's `name` and `description` hold more than spaces
  (`ck_post_publishers_name`, `ck_post_publishers_description`), their only length rules are the `varchar` bounds, and a
  blank description became NULL. Its Rollback drops the columns and restores the length checks.
- A post publisher's key is lowercase snake_case (`059-publisher-snake-keys`, `ck_post_publishers_key`), and so are the
  registry publisher ids and marketplace site keys it comes from. Its Apply rewrites the stored publisher keys (numbering
  a taken one `_2`), the `ocharo.` and `marketplace.` catalog keys in `scfd.catalog_sources` and `scfd.post_sources`, so a
  turned-off entry stays off, and the `postPublisher` context of subscriptions and selectors. Channel ids, search keys,
  reader keys and the delivered event history keep their hyphens. Its Rollback drops the check and restores the hyphens.
  Edge case: with publisher keys that differ only by a doubled hyphen (`a-b` and `a--b`), the second is renamed `a_b_2` while its selector and subscription context becomes `a_b`, the other publisher's key.
- Every publisher has an update time (`060-publisher-update-time-required`): `scfd.post_publishers.updated_at` is NOT
  NULL, since the save interceptor stamps it on an insert too, and a row without one takes its `created_at`.
  `scfd.post_sources.updated_at` stays nullable. Its Rollback drops NOT NULL and keeps the times.
- No post embeddings until search and RAG are designed (`061-drop-post-embeddings`): drops `scfd.post_embeddings`;
  `scfd.post_texts` and the function `scfd.search_text` stay. Its Rollback re-creates the table empty, with its keys and
  checks; the vectors it held are gone.
- The metering table is resource usage (`062-resource-usage`): renames `scfd.usage` to `scfd.resource_usage`, its column
  `meter` to `resource`, and the constraints and indexes named after them; the rows stand. Its Rollback restores the old
  names.
- Capture bodies are kept 60 days (`063-capture-retention`): a retention policy with a longer `raw_ttl`, or with none
  (`standard`, `telegram`, `x`, `intake`), takes 60 days; `meta` stays at 30, since the shorter limit wins, and `youtube`
  keeps no body. Stored captures of those four expire 60 days after capture, and the engine worker scrubs a body past its
  expiry (`Posts/posts.md`). Its Rollback restores the limits and expiry times; a scrubbed body stays cleared.
- The scrub has its own index (`064-capture-scrub-index`): `scfd.ix_captures_body_expiry` on `expires_at` holds only
  captures with a body and no scrub. Under `ix_captures_expiry` every batch read each bodyless capture again, since one
  that kept no body is never marked scrubbed. `scfd.captures` is partitioned, so the build cannot be concurrent and
  holds capture writes while it runs. `ix_captures_expiry` stays until 065; its Rollback drops the new index only.
- The first expiry index is gone (`065-drop-capture-expiry-index`): drops `scfd.ix_captures_expiry`, which only the scrub
  read and no query has used since 064. The drop of a partitioned index cannot be concurrent. Its Rollback builds the
  index again on `expires_at` where `scrubbed_at IS NULL`, holding capture writes while it runs.
- A delivered event keeps its links as written, so one from before 035 named a `links[].lastCheckRunKind` `discover`,
  `harvest` or `process`, which no consumer reads into `WorkType?`. `066-payload-stage-kinds` gives those values in
  `scfd.subscription_event.payload` 035's new names in the snake_case the payload writes (`post_preview_capture`,
  `post_follow_up_capture`, `post_content_processing`) and changes nothing else in a payload. It first records each value
  in `scfd.stage_kind_rewrites`: the event's `event_id`, the value's `path` inside the payload and its `old_value`. A
  rerun finds no old value, so it adds no record and keeps those there. Its Rollback restores only the recorded paths of
  the recorded events, skips an event that is gone and drops the table; every other event keeps its names. Decided
  2026-12-06.
- A boolean column is a predicate and an audit column says updated (`067-flag-and-update-names`): every boolean column
  takes `is_` (`turned_on` → `is_turned_on`, `wants_ai` → `is_ai_wanted`), and `changed_at` and `changed_by` on
  `scfd.catalog_sources` and `scfd.subscription_selectors` are `updated_at` and `updated_by`, with the constraints and
  `ix_link_schedule_is_due` named after them; the rows stand. No stored document is keyed by a column name. Contract
  members and their wire names are unchanged apart from `changedBy` → `updatedBy` and `changedAtUtc` → `updatedAtUtc`.
  `last_changed_at` on `scfd.posts` and `scfd.post_links` stays. Its Rollback restores the old names.
- 041 renamed entities to subjects but left the old name `entityType` in stored tag flags, which split the flag counts in
  two, and in tagging evals. `068-subject-type-values` writes `subjectType` in `scfd.post_tags.flags[].field` and, for the
  use case `post-tags` alone, in the AI module's eval records: the `entityType` key and flag fields of an expected or
  scored answer (`ai.ai_eval_items`, `ai_eval_batch_items`, `ai_eval_scores`) and the score field, severe miss and miss
  entries (`ai_eval_sets`, `ai_eval_batches`, `ai_eval_scores`). A table or column the AI module has not made is skipped.
  It first records each value in `scfd.subject_type_rewrites` (`target` table and column, `row_key`, `path`, `old_value`,
  and a tag row's `created_at` as `row_stamp`). Its Rollback restores only the recorded values, skips a row that is gone,
  a tag row written again and a value that no longer reads `subjectType`, and drops the table. Eval inputs and
  `ai.ai_inferences` stay. Decided 2026-12-06.
- Every contract boolean is a predicate and a post's last change is its last update (`069-predicate-and-update-keys`):
  `last_changed_at` on `scfd.posts` and `scfd.post_links` is `last_updated_at`, and stored documents take the new keys:
  `scfd.runs.frozen` (`pipeline.isPinned`, `pipeline.scope.isRestrictedToPath`, `pipeline.schedules[].isEnabled`,
  `pipeline.schedules[].stage.isDisabled`, `pipeline.steps.*.isEnabled`, `stage.isDisabled`,
  `adapter.steps[].isOptional`, `postSource.isTurnedOn`, `postSource.isAiAllowed`), `scfd.pipelines.scope`
  (`isRestrictedToPath`), `scfd.pipelines.step_overrides` (`*.isEnabled`), `scfd.schedules.stage_options`
  (`isDisabled`), `scfd.subject_events.payload` (`occurrence.isPredicted`, `previous.isPredicted`) and
  `scfd.subscription_event.payload` (`lastUpdatedAtUtc`). The wire names follow, 067's unchanged ones included. It first
  records each key in `scfd.predicate_key_rewrites` (`target`, `row_id`, `path`, `new_key`). Its Rollback renames only
  the recorded keys back, skips a row that is gone, drops the table and restores the column names. Decided 2026-12-06.
- Stored booleans read as predicates and what said change says update (`070-stored-predicate-and-update-names`):
  `scfd.post_revisions.changed` is `updated_fields`, `scfd.subject_events.type` reads `subject.updated` and
  `occurrence.updated`, and stored documents take the new keys: post envelopes in `scfd.posts.base`,
  `scfd.link_readings.fields` and `scfd.subscription_event.payload` (`language.isMixed`, `prices[].isNegotiable`,
  `dates[].isYearInferred`, the listing's `offers[].isNegotiable`, `features[].isPresent`, `publisher.isVerified` and the
  paths that name them), `scfd.runs.frozen` (`adapter.steps[].requires.shouldQueueAtHostPace`), `scfd.work_item.plan_ref`
  (`requirements.shouldQueueAtHostPace`) and `scfd.subject_events.payload` (`updates`). A model's answer keys stay,
  `scfd.post_tags.domains[].primary` among them. It first records each rename in `scfd.stored_name_rewrites`. Its Rollback
  restores only what is recorded, drops the table and restores the column name. Decided 2026-12-06.
- What 070 left (`071-post-update-and-result-names`): 070 renamed `language`, `prices[]`, `dates[]` and `extras.listing`
  in the post envelopes, not `extras.event`, and left `scfd.processing_results` and `scfd.subject_relations`.
  `scfd.subject_relations.changes` is `updates`, with its check and not-null constraint, and stored documents take the
  new keys: `extras.event.language.isMixed` and `extras.event.offers[].isNegotiable` in `scfd.posts.base`,
  `scfd.link_readings.fields` and `scfd.subscription_event.payload.base`, and `isFromCache`, `isInputTruncated` and
  `inferences[].isPriced` in a `rental-terms@2` result of `scfd.processing_results.result`. A model's answer keys stay,
  `scfd.post_extractions.answer` `relation.changes` among them. It first records each rename in
  `scfd.nested_name_rewrites` (`target`, `row_id`, a processing result's processor in `row_part`, `path`, `new_name`).
  Its Rollback renames only the recorded keys back, skips a row that is gone, drops the table and restores the column and
  constraint names. Decided 2026-12-06.
- A saved reading keeps a copy of its listing (`072-saved-reading-listing-names`): the `saved-reading@1` processor
  stores its reading's `extras.listing` as `scfd.processing_results.result.listing`, which 070 and 071 left under the old
  names. The copy takes 070's listing names: `offers[].isNegotiable`, `features[].isPresent`, `publisher.isVerified` and
  the `evidence[].path` and `unknownValues[].path` that name those. It first records each rename in
  `scfd.copied_listing_rewrites` (`capture_id`, `processor`, `path`, `new_name`, a renamed value's `old_name`). Its
  Rollback restores only what is recorded, skips a result that is gone and drops the table. Decided 2026-12-06.
- A link reading has no `ai` column (`073-drop-link-reading-ai`): drops `scfd.link_readings.ai`, which the baseline made
  and no code wrote or read. Its Rollback adds it back empty.
- A reader's own evidence keys read as predicates (`074-reader-evidence-names`): they are SCFD's derived keys, not a source's
  vocabulary. The Domtut reader's `priceNegotiable` in `extras.source.fields` (schema `domtut.ad.v1`) is `isPriceNegotiable`;
  the Anons projector's `timeConflict` is `hasTimeConflict` and the Instagram reader's `requiresReview` is `isReviewRequired`,
  in `extras.schemaOrg.{anons,instagram}` and in the event mapper's copy `extras.event.schemaOrg`, of `scfd.posts.base`,
  `scfd.link_readings.fields` and `scfd.subscription_event.payload.base`; a delivered post's links keep the Domtut fields too
  (`scfd.subscription_event.payload.links[].sourceFields`). The Telegram reader's `edited` is `wasEdited` in a
  capture's evidence. A post stores the page metadata the reader returns as `extras.openGraph`, so `edited` and the
  Instagram `requiresReview` are also stored there; 074 left those two copies and `075-opengraph-reader-keys` renames
  them. A capture's content projection is hashed, so the Anons projection keeps `timeConflict` and the Telegram
  projection keeps `edited`, the names the stored hashes were taken from; no `num_sig` or duplicate identity holds a
  renamed key. It first records each rename in `scfd.reader_key_rewrites` (`target`, `row_id`, `path`, `new_name`). Its
  Rollback renames only the recorded keys back, skips a row that is gone and drops the table. Decided 2026-12-06.
- A reader's page metadata keeps its evidence (`075-opengraph-reader-keys`): the extractor stores the metadata a reader
  returns as `extras.openGraph`, and the Instagram and Telegram evidence sits beside it. `extras.openGraph.instagram`
  `requiresReview` (a post that is not an announcement) is `isReviewRequired` and `extras.openGraph.telegram.edited` (every
  Telegram post) is `wasEdited`, in the three envelopes 074 walked: `scfd.posts.base`, `scfd.link_readings.fields` and
  `scfd.subscription_event.payload.base`. A name is renamed only when the old key is there and the new one is not. It
  leaves on purpose every key outside those two paths: other schemas' own keys (`extras.openGraph.other.*`,
  `extras.other.timeConflict`, `extras.source.fields.priceNegotiable` of `other.ad.v1`) and the hashed projections'
  `extras.feed.telegram.edited`. It first records each rename in `scfd.opengraph_key_rewrites` (`target`, `row_id`,
  `path`, `new_name`). Its Rollback renames only the recorded keys back, skips a row that is gone or a document that no
  longer holds the key, drops the table and keeps a key written since. Decided 2026-12-06.
- A publisher always says what it is (`076-publisher-description-required`): `scfd.post_publishers.description` is NOT NULL,
  and `ck_post_publishers_description`, which was `description IS NULL OR btrim(description) <> ''`, is replaced by
  `btrim(description) <> ''`. The host's startup sync stores publishers after the migrations run, so Apply first fills each publisher
  with no description from a list written into it: the descriptions the code declares by key, the Ocharo registry's
  publishers (`sources/Module/Ocharo/ocharo-event-sources.json`) and the marketplace sites (`MarketplaceSite`).
  BirBir, HATA, Joymee and OLX can also match their legacy name-derived keys. Migration 076 retains their keys and IDs. It
  first records each publisher it fills in `scfd.publisher_description_fills` (`id`, `key`, `old_value`, always NULL), and
  a publisher with no description and a key no declaration names stops the migration with that key; nothing gets a
  placeholder or the publisher's name. A rerun finds nothing left to fill and keeps the records. Its Rollback restores the
  old check, drops NOT NULL, gives only the recorded publishers no description again, keeps a publisher written since and
  drops the table. Decided 2026-12-06.
- `077-post-publisher-logo` adds `scfd.post_publishers.logo_file_id`, a nullable UUID reference to the publisher's logo
  in Files.
- `078-publisher-registration-flag` renames `scfd.post_publishers.is_declared` to `is_registered` and preserves each
  publisher's membership flag. Its Rollback restores the original name.
- `079-source-asset-uuid-v7` adds `scfd.new_uuid_v7()` for favicon and image job IDs. The generator uses the
  PostgreSQL 16 functions for time and random bytes. Its Rollback drops the function. Existing asset IDs stay valid.
- `080-enum-member-names` renames 26 columns to their C# member's name (`kind` to `type`, `state` to `status`, `mode` to
  `mode_type`, `role` to `role_type`) and the native enum types `post_source_robots_policy` and `post_source_state` to
  `robots_policy_type` and `post_source_status`. Constraint and index names stay. The Rollback restores the old names.
  Stored JSON documents keep their old keys until `106-stored-member-names`. It also redefines
  `scfd.search_event_spans` to read the stored dates' `roleType` and `certaintyType` and the extraction occurrences'
  `certaintyType`; the Rollback restores the old keys.
- `081-post-source-shape` addresses a post source by what it is. It adds the unique snake_case `key` (`ux_post_sources_key`,
  held by `ck_post_sources_key`), the native enums `type` (`post_source_type`) and `read_method` (`post_source_read_method`),
  and the canonical `url`, with `ux_post_sources_address` on `(type, url)`; fills them from each row's family and handle;
  renames `display_name` to a required `name` (a row without one takes its handle, cut to 200); then drops `family`,
  `handle`, `posture`, `authority`, `ux_post_sources_handle`, the `post_source_family` and `post_source_posture` types and
  `captures.posture`. `permission`, `host_state.permission` and `host_policies` stay. Every row keeps its id. A manual
  (import-only) web row takes `https://{host}/import`, so it never shares an address with the collection row of its host
  (the BirBir import and collection sources share `birbir.uz`). A row the new shape cannot express is retired (key
  `..._legacy`, url `urn:scfd:legacy-source:{id}`). The Rollback rebuilds the legacy columns from the type, read method,
  address and permission (authority 50; a restricted web source returns as manual with consented intake, Instagram as
  official, any other as own fetch), restores `captures.posture` from the source's posture, drops the two unique constraints,
  renames `name` back to a nullable `display_name`, then drops the key check, the new columns and types, in reverse order of
  Apply; it does not restore a retired row, and a row that shares a family and handle with an older row takes its id as a
  suffix.
- A post source names no check policy (decided 2026-12-09): `082-drop-source-check-policy` drops
  `scfd.post_sources.check_policy_id` with its foreign key `fk_sources_check_policy`. `scfd.check_policies` and its two rows
  stay for the re-check contract. A new link takes `check_capability` `full` when its source's pipelines declare a check
  schedule and `none` when they declare none. Its Rollback adds the column back nullable and empty, with the foreign key.
- The wire schema ids are `wod.*` (`wod.event.v1`, `wod.post.v1`, `wod.listing.v1`; renamed in code from the old prefix on
  2026-12-10, d5bf6e59, with no data change): `083-wod-schema-ids` rewrites the stored old ids to the new ones, in
  `scfd.subscriptions.schema` and in every jsonb document of the `scfd` schema (a post's `base.schema` and
  `extras.listing.schema`, a delivered event's payload, a link reading's fields). Only a JSON string value that is exactly an
  old id changes. A rerun finds nothing left to do; its Rollback is a no-op (a rewritten value cannot be told from one the code wrote as `wod.*`, and the release before 083 already reads the `wod.*` ids).
- `084-run-change-notify` adds the function `scfd.notify_run_changed()` and the `AFTER INSERT OR UPDATE ... FOR EACH ROW` trigger
  `trg_runs_notify_changed` on `scfd.runs`. The trigger only calls `pg_notify('scfd_run_changed', …)` with the run's id, pipeline id,
  post source id and status, which the module's run change feed listens for (`Engine/engine.md` § Run feed); it changes no data.
  Its Rollback drops the trigger and the function.
- `085-post-publisher-logo-required` makes `scfd.post_publishers.logo_file_id` mandatory. Apply stops and names
  every publisher still missing a logo.
  [Offline preparation](../../../../../deployment/deployment.md#upgrade-a-legacy-database)
  commits through 084 and verifies the Files references before normal migration resumes. Startup sync happens
  after migrations and cannot supply a missing logo in time for 085. Rollback drops `NOT NULL` and keeps the IDs.
- Every source's categories share one table (`086-content-source-categories`): `scfd.content_source_categories` holds a row per
  external category of a content source (`id`, `content_source_key`, `external_key`, `route`, the two times). A row's identity
  is its external member (see `087`); the pair (`content_source_key`, `route`) is unique too (`ux_content_source_categories_source_route`; the
  schema is SQL-owned, so EF declares no index). `external_key` is the external enum member's name in snake_case. The internal category
  is not stored; its mapping is logged for telemetry later (developer, 2026-12-13).
  A host maps the table by composing a source's categories (`AddScfdContentSourceCategories`).
  [SCFD startup sync](../ContentPackages/content-packages.md) writes the rows. Rolling back 086 drops the table.
- A category row is identified by its member (`087-content-source-category-member-identity`): `ux_content_source_categories_source_external` makes
  (`content_source_key`, `external_key`) unique, and the route constraint stays, so a source can move a member's route and keep the row.
  Its Apply adds the constraint once and stops with a unique violation if a source holds one member twice; its Rollback drops it.
- Three entity changes (`088-entity-updates`, developer, 2026-12-14). The publisher store takes the entity's name: `scfd.post_publishers` is
  `scfd.content_publishers`, its primary key, checks, unique indexes and not-null constraints renamed to match (the foreign key
  `fk_post_sources_post_publisher` stays). A post source's `type` (`post_source_type`) is `platform_instance_type`
  (`scfd.platform_instance_type`): `web` is `other`, the other eight labels stay. SCFD has no permission for a source, so the migration drops
  `post_sources.permission`, `host_state.permission`, `host_policies.permission` and the type `post_source_permission`, the pipeline
  status `pending_approval` and the pause reason `permission` (`ck_pipelines_pause`). Its Apply first moves every `pending_approval`
  pipeline to `active`, keeps a pipeline paused for `permission` paused for `operator`, and turns off a source whose permission was
  `denied`: its catalog entry in `scfd.catalog_sources` (every source of that entry stops with it), or, with no catalog key, the source's
  status becomes `paused`. A restricted source's pipelines run once the migration is applied. Its Rollback restores the schema with
  every permission `open`; `other` returns as `web`, and what the permissions held, the pipelines' old status and pause reason and the
  off state stay lost.
- `089-content-sources` moves source identity and registration to `scfd.content_sources`. SCFD settings keep the
  same ID in `scfd.post_sources`. Each category references its source by ID and key. The migration removes category
  rows that have no matching source and fills missing update times from creation times.
  - The migration records publisher and source keys it actually changes in `scfd.content_key_rewrites`. Rollback
    restores the recorded key only when the row still has the replacement key and the former key is free.
    A publisher or source that already used its declared key keeps it.
  - The catalog keys `ocharo.{legacy}` and `marketplace.{legacy}` move to `{declared}` in `scfd.catalog_sources` and
    `scfd.post_sources.catalog_key`, skipped when the declared key is already in that table. The `postPublisher`
    context in subscriptions, their selector refs and `scfd.subscription_selectors` follows only the publisher
    renames made. Both are recorded; rollback reverts a context only when its publisher's key reverts.
  - Rollback drops the rewrite records after use. It preserves filled update times. Removed categories and sources
    created without SCFD settings cannot be recovered by rolling back.
- `090-content-source-rename` names SCFD's source by the ECA word (developer, 2026-12-14): a post is something posted,
  a content source can be anything. `scfd.post_sources` becomes `scfd.content_source_settings` with an `id` of its own
  (UUID v7); `content_source_id` keeps the old id as one unique foreign key to `scfd.content_sources (id)`, so a content
  source keeps one settings row.
  - Every `post_source_id` (`captures`, `discoveries`, `enumerations`, `pipelines`, `post_links`, `source_assets`)
    becomes `content_source_id`, values kept, and all but `captures` reference `scfd.content_sources (id)`;
    `processing_runs.post_source_ids` becomes `content_source_ids`. The types `post_source_status` and
    `post_source_read_method` become `content_source_*`.
  - Constraint and index names follow, and `notify_run_changed` sends `contentSourceId`.
  - The stored JSON the code reads back, the documents 052 renamed (`subscriptions.selector` and `.context`,
    `subscription_selectors.selector`, `subscription_event.matched` and `.payload`, `runs.frozen`,
    `search_snapshots.criteria`, `subject_relations.offer`), turns every `postSource*`, `postPublisher*`,
    `{x}PostSource*` and `{x}PostPublisher*` key into `contentSource*`, `contentPublisher*` and `{x}Content*`; the
    match clauses `postSources` and `no-post-source` become `contentSources` and `no-content-source`. Its rollback
    turns every such content key back, rows written since 090 included.
  - Rollback restores 089's schema exactly; the settings rows lose their own id.
- `091-category-route-transfers` checks unique routes per source at commit. A swap or a transfer to a
  new member can complete in one transaction. The source and member pair remains immediately unique.
  Rollback restores the immediate route check and keeps the rows.
- `092-host-source-availability` drops `is_registered` from `scfd.content_publishers` and `scfd.content_sources`.
  A row says what is stored; what a host may run is its in-memory `EligibleContentSources`, filled by its own sync.
  It is marked `-- @contract since=v0.4.32`, as `102`, `103`, `109`, `111` and `114` are; `104` and `108` say `v0.4.30`,
  `106` `v0.4.1`. Rollback adds both columns with `true` for the stored rows, no default on future writes and the constraint names they had at 091. The previous flag values cannot be
  reconstructed from the current host.
- `093-post-link-pipelines` adds `scfd.post_link_pipelines`: which pipelines found a link
  (`../Delivery/delivery.md` § Which pipeline found a post). Stored links are filled in this order:
  - the captures of runs that find links, the results pages that listed the link (`discovery_scopes`), and the check rows of
    finding runs that read it unchanged;
  - every link of a source with one pipeline;
  - an imported link none of the above filled, for every pipeline of its source;
  - a link is imported when a capture of it was saved without a run, or no capture of it names one. `is_imported` is true on the
    rows the last two fills add for such a link.
  - Unknown stays empty: a second pipeline that found a link and left none of these. Its next run that finds the link adds the
    row. Rollback drops the table; a later Apply fills it again.
  - The foreign keys are added after the fill, so writers of `scfd.post_links` and `scfd.pipelines` wait only for their check,
    under a second at 250,000 links, and not for the fill. That holds for a store at 091. An upgrade from 084 commits 085 to
    094 together, so the locks of 090 last through the fill: 2.6 s on Haven's 18,685 links.
- `094-link-last-read` adds `last_read_at` to `scfd.link_schedule`: when the link's newest saved text was read, changed
  or not. Neither stored time says that: `post_links.latest_captured_at` moves only with a changed capture and is joined
  to its `captures` row, and `link_schedule.last_seen_at` also moves with a check that read no text. The column sits on
  `link_schedule` because every read rewrites that row. No column holds the newest evidence: it is the later of
  `last_seen_at` and `last_checked_at`, which both hold the time a page was read.
  - A stored link has no value until its next read. Reads take the later of the column and `latest_captured_at`, so such a
    link starts at its newest changed capture and no row is written under the lock. The check log says when an unchanged read
    was stored, not when its page was read, so it is not used. Rollback drops the column; older code compares with
    `latest_captured_at`.
- `095-read-path-indexes` builds three indexes concurrently. `scfd.ix_posts_last_updated` holds the unmerged posts by
  their last update, for the newest posts and the selector preview; every post update maintains it.
  `scfd.ix_work_item_host_lane` tells the hosts health which lanes ever had work without a read of the finished items.
  `scfd.ix_subject_relations_offer` keeps its name and takes the key the listing lookup reads, `contentSourceId`, in place
  of the `sourceId` 042 gave it; a lookup reads the table while it builds. Rollback drops the first two and restores 042's key.
- `096-capture-partition-upkeep` replaces `scfd.ensure_capture_partitions` so that any host may call it at any time. One
  caller works and the others return at once. A month that `scfd.captures_default` already holds captures of gets no
  partition, since PostgreSQL refuses it and no row is moved; a warning names the month and the months after it still
  get theirs. A build waits at most 5 seconds for `scfd.captures`; then the call stops, and that month and the ones
  after it wait for the next call. The boot checks this month after its call, whether that failed or stopped early, and
  fails when the month has no partition, unless `scfd.captures_default` already holds captures of it; any other failure
  is logged and left to the daily upkeep. Rollback restores 032's function; the partitions stay.
- `097-pipeline-plan-targets` adds `scfd.pipelines.target_key` and `plan`: a pipeline a source's plan declares holds its
  target's key and the target as last applied, both NULL or both set (`ck_pipelines_target`), and one row per target of a source
  (`ux_pipelines_content_source_target`). Standing rows stay NULL until the startup sync adopts them by URL. Its Rollback
  drops both columns; the next start of a release with 097 adopts the rows again and writes their declared limits and names.
- `098-schedule-turned-off` adds the nullable `scfd.schedules.turned_off_at`, when an operator turned the schedule off. A standing
  row that is off and was queued before takes `last_queued_at`, since only a row that was on is ever queued. Rows of a
  pipeline that went off by itself stay NULL, and so does a row the scheduler stopped for a cron or time zone it cannot
  read: that row keeps its `next_due_at`, which every save that turns a row off clears. Its Rollback drops
  the column; a later Apply writes `last_queued_at` again, not the time the operator chose.
- `099-work-item-open-index` builds `scfd.ix_work_item_open` concurrently: the queued and running items in claim order
  (`priority DESC, due_at, id`), so a claim stops at the first item it can work on (`../Engine/engine.md` § Claims and
  completion). 001's claim index holds one state and starts with the host, which gives no such order. Rollback drops it.
- `100-refusal-times` adds `discoveries.refused_at`, when the host last refused the listing, and `host_lane.recovered_at`,
  when the lane read a listing's own page again after refusals; a results page does not count. A refusal is the listing's
  own when the lane recovered since its last one (`../Engine/engine.md` § Discovery). Stored rows start unknown. Rollback drops both and keeps the counts.
- `101-ai-queue-reads` adds `content_hash` and `prices_hash` to `scfd.post_revisions`: which revisions hold one text and one
  price (`../Tagging/tagging.md`, the cap on invalid answers). No stored value told it: `updated_fields` names a change, not
  a value, and an answer row keeps its last revision only. A stored post's current text is filled back to the revision that
  brought it, and its current prices to the later of that revision and the one that brought them; an older revision keeps
  NULL and counts for no text.
  - It rebuilds `scfd.ix_post_work_due` concurrently on (`kind`, `not_before`, `post_id`), the order a claim reads. Measured on
    100,000 due rows of two kinds queued at one instant: a claim of 10 took 55 ms before and 0.5 ms with the index and a query
    per kind; either alone changes nothing. A claim scans the table while the index builds.
  - Rollback drops the columns and restores 012's key. A later Apply fills the current revisions only.
- `102-robots-per-origin` adds `scfd.host_state.robots`: what the `robots.txt` of each of a host's origins (scheme, host,
  port) answered, by origin, or the redirect its read stopped at (`sources/Collection/README.md` § Fetching). It drops the
  four `robots_*` columns, which held one answer for the whole host, and copies nothing: each origin's file is read again
  before its next page. Rollback brings the four back empty.
- `103-scope-first-seen` adds `scfd.discovery_scopes.first_seen_at`, when a section first found a discovery: a listing one
  section found in March is new to the section that finds it today. A stored row takes the discovery's own first sighting,
  the only one known, and a later sighting never changes it.
  - `scfd.ix_discovery_scopes_first_seen` (`pipeline_id`, `first_seen_at DESC`, `discovery_id DESC`) is the order a page of a
    section's discoveries reads. Measured on 120,000 rows of two sections: an unfiltered page of 50 read 5,645 buffers in
    52 ms before and 164 buffers in 0.2 ms with it, the first page and one in the middle alike.
  - A page filtered by status keeps no such gain: the status stands in `scfd.discoveries`, and the query read all of it,
    2,950 buffers for `failed` and 4,283 for `pending` on 120,000 rows, in 10 to 14 ms.
  - It drops 008's `ix_discovery_scopes_recent`, which no query read: none orders a section by its last sighting.
  - Filling 120,000 rows took 3.7 s and the build 0.5 s; both indexes are built and dropped concurrently.
  - An older host that writes a new discovery while 103 runs can leave its row unfilled, which fails 103 once at
    `SET NOT NULL`; a second run fills the row and succeeds.
  - Rollback drops the column with its index and builds 008's index again. A later Apply takes the discovery's first
    sighting for every section.
- `104-subject-names` adds `scfd.subject_names`: a row per name a subject is found by, its keys and its names in lower case,
  each kind under its own trigram index (`../Subjects/subjects.md` § Finding a subject by name). A trigger on
  `scfd.subjects` writes the rows and a deleted subject takes them along, so the Apply fills the standing ones once, after
  the trigger holds the table; an older release writes subjects as before. The trigger deletes a lost name's row; the lint
  reads that as a delete of the migration's own, so the file says why and carries the contract marker. Rollback drops the
  table, the trigger and its function; the names stand in `scfd.subjects`.
  - The fill holds the subjects against writers: 1.4 s for 15,317 of them, 11 to 23 s for 60,000 on a busy machine. A larger
    store takes longer; no command timeout ends a migration (`StoreUpkeepConnectionFactory`).
- `105-olx-start-addresses` drops the newest-first parameter from OLX's start addresses, since OLX's `robots.txt` disallows a query
  with `search[` (`sources/OlxAdapter/olx-adapter.md` § Start addresses). A pipeline of an OLX source that starts at a catalog
  address with `search[order]=created_at:desc` alone, in either spelling, takes the plain address in `scope` and `scope_key`; its id,
  plan, schedules, links and history stay. The startup sync then adopts it by that URL, or updates the one it already declared.
  - An address with any other parameter stays, and so does one whose plain address another pipeline of the source holds; of two
    that would meet, the declared one moves, else the older. A pipeline left behind is refused at each run until an operator
    changes its address or turns it off. If it is a declared one, the sync stops the start with `RouteTaken` and names the holder.
  - Unfinished work moves too. A run queued before 105 holds the old address in its work item, and `robots.txt` refuses it there:
    the run fails, and counts as one failed run of the ten that turn schedules off. It pauses no lane, pipeline or source. So
    the queued and running items on such an address, or on a later page of it, take the plain one. Where the run and step
    already hold that target, the extra item is closed as `blocked`, and a run left without work is finished.
  - The scope a run froze stays as it was queued; nothing fetches it. A discovery walk starts again at its first page, since its
    stored pages name the old address and the two orders list different pages.
  - `scfd.start_address_rewrites` records each pipeline moved. Rollback restores only those that still start at the plain address
    and whose former one is free, and drops the table. Moved work keeps the plain address, which an older release reads too.
- `106-stored-member-names` gives the stored documents the member names v0.4.1 gave the types that read them (`kind` to `type`,
  `precision` to `precisionLevel`, `tier` to `tierLevel`, `role` to `roleType`); `080` renamed the columns only, so an upgraded
  store answered 500 for every post. The Apply lists the columns; each name moves only where its type had it, and a processing
  result's by its own `schema`, so another processor's result stays.
  - What a publisher, an operator or an adapter named stays: `schemaOrg`, a listing's attributes, a scope's parameters, a tag
    flag's `field`. So do the keys of a source's native fields, but for the five sources whose own types were renamed.
  - What names a member moves with it: `evidence[].path`, `unknownValues[].path` and `sourcePath` of a listing, `field` in an
    occurrence's history, and `post_revisions.prices_hash`, which hashes the stored prices.
  - An extraction's flag names a member by its JSON path, so the `field` of `post_extractions.flags`, of the answer's own `flags`
    and of `extras.listingAi.flags` takes the new one: a whole path, by the use case (`propertyKind` to `propertyType`,
    `occurrences[0].precision` to `occurrences[0].precisionLevel`). A path no pair names stays. The model's `author.kind` takes
    `author`, which the listing check flags. A path clipped at 40 characters reads the same either way.
  - `post_revisions.updated_fields` takes `type` for `kind` and `formatType` for `eventKind`. A revision is written once, so
    Rollback renames back only those `106` recorded; one written since keeps its `type`.
  - A run frozen before a source had a `key`, `url`, `platformInstanceType` and `readMethod` takes them from its source's row
    as it stands when `106` runs: OLX's 442 old runs say `sitemap`, since the package sync corrects the row to `page` later.
  - `scfd.stored_member_rewrites` records each document with the hash of its new text, and the old document only when renaming
    back would not give it exactly: one that held both names, where the new one stays, and every frozen run. A row per name would
    be 1.6 million rows for 18,685 posts; this is 189,000 rows and 42 MB. Rollback restores a document only while it still has
    that hash, so one written since stays, and drops the table.
  - It takes 42 s for that store, nearly all in one statement. It locks the rows it rewrites and keeps their tables from
    schema changes only, but commits with `104` and `105`, so `104`'s lock holds the writers of `scfd.subjects` for that time.
- `107-post-year-index` indexes the year a post without an occurrence counts in, its posted year or else its first-seen year, for the
  year of a subject search (`../Subjects/subjects.md` § Searching by year). It is built concurrently, so it blocks no writer, and a
  retry drops an unfinished build first. 144 kB and 0.4 s for 18,685 posts. Rollback drops it; the search then reads each document.
- `108-subject-name-index` drops the trigram index on `scfd.subjects.name_key`, which no statement reads since names are
  matched through `scfd.subject_names`. It is dropped concurrently, so it blocks no writer. Rollback builds it again.
- `109-post-search-terms` adds `scfd.post_search_terms`, a row per post a search can return: its text vector, its title as a search
  compares it, and the listing facts it states (`../Search/search.md` § Query shape). A search built all of it again for every
  match. Two triggers on `scfd.posts` write the row in the post's own transaction and delete it once the post is gone, merged or
  purged, so older releases keep it in step. It drops `ix_posts_search_terms`, which indexed the same vector as an expression.
  - Each statement commits by itself. The fill leaves out a post some writer holds, since a transaction that writes several
    posts could else wait for the fill while the fill waits for it; a second statement takes those few under the posts lock,
    which every such transaction holds. A second run writes what is missing. The index is built concurrently, since the
    triggers write its table.
  - A writer of a post already filled waits until the fill ends, and it holds the posts lock meanwhile, so an older host that
    still collects saves nothing for that long.
  - 200,000 synthetic posts of 130 words took 38 s to fill and 13 s to index on a busy machine, in a plain build; the concurrent
    one takes longer. They take 923 MB, against a posts table of 1,041 MB and 111 MB for the index it drops. Two such vectors
    fill a page; a store of short posts takes less.
  - Rollback builds `ix_posts_search_terms` again and drops the table, its triggers and its functions.
- `110-image-queue-stamps` adds `images_tx` to `scfd.posts` and `scfd.post_links`: the transaction that last changed what a post's
  images are queued by, so a pass of the image queue reads the changes alone (`engineering/deployment/deployment.md` § Private
  source media). Triggers stamp it for every writer. Standing rows keep null, since a host's first pass reads every post; the
  two partial indexes hold the stamped rows only. Rollback drops the columns with their triggers and indexes.
- `111-overview-count-indexes` adds the two indexes the source overview counts posts from (`../Sources/sources.md`):
  `ix_post_links_post_content_source` replaces `ix_post_links_post`, whose one column it starts with, and
  `ix_post_link_pipelines_first` is new. 200,000 links took 0.4 s and 25 MB, 6 MB of it in place of the old index.
  Rollback builds the old index again.
- `112-category-declaration` adds `category_set_key` to `scfd.content_source_categories`, the declaration's name for the enum
  a row's member belongs to, and lets `route` be null for a member its declaration gives no route. The next sync fills the
  key on every stored row it declares. Rollback drops the column and gives a row without a route `/unrouted/{external_key}/`.
- `113-host-pause-challenge-type` adds `scfd.host_state.pause_challenge_type`, the kind of check that started a host's
  pause, as the member name `host_lane.last_challenge_type` holds too. A stored pause has none until the next refusal.
  Rollback drops the column, so a running pause loses its kind and keeps its reason.
- `114-drop-source-pause` takes the operator's pause off a source: an operator pauses its pipelines. A `paused` source becomes
  `active`, each `active` pipeline of it becomes `paused` for the reason `operator`, and the type `content_source_status` loses the
  label, so no stored pipeline starts to collect. A pipeline that already had a pause, or was proposed or archived, stays, and so do
  the schedules and the queued runs: they wait until an operator resumes the pipeline.
  - The source itself counts as active again: the image copy asks for its posts' missing images, an import-only source takes
    listings, and a pipeline a later plan adds to it starts active.
  - The type is built again without the label, so a host that was running reads the new type only after a restart, and a release
    before it, whose claim names `paused`, refuses to start (`-- @contract`).
  - Rollback gives the type its label back and leaves the rows: which sources were paused is not kept, and their pipelines stay
    paused, so an operator resumes each one.
- `115-run-sections` adds `section_url` to `scfd.work_item` and `scfd.discovery_scopes`, the listing a run was asked to collect,
  and `observed_category_path` to `scfd.step_attempts`, what the ad's own page named. All three are nullable and stored rows keep
  null, which reads as not recorded. Rollback drops them.
- `116-drop-enumeration-complete` drops `scfd.runs.is_enumeration_complete`, which finishing work wrote and no decision read.
  Rollback adds it again, `false` on every run.
- `117-clock-times` takes two times from SCFD's clock. `scfd.ensure_capture_partitions(months_ahead, at_time)` makes the
  partitions of the month `at_time` lies in and the ones after it; the call without a time stays for a release before `117` and
  still reads the server's clock. `001` runs before any host, so a new store also has the partitions of the server's months.
  - `scfd.source_image_policy.collect_after`, the time images are collected from, may be null: no host has set it yet
    (`../Media/media.md`). `023` had stamped the server's time; a store without a post link gives it up, any other keeps it. A
    release before `117` queues no image while it is null.
  - Rollback restores `096`'s function and gives a missing cutoff the server's time, or the first post's when that is earlier.
- A new table is created as `scfd.<plain name>`. The unified listings table will be `scfd.residential`; it does not
  exist yet.
- No plain name is a Postgres reserved word, so every object kept its old name minus `harvest_`.
