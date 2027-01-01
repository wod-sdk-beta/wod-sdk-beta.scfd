# Persistence/

`ScfdDbContext` is a pure mapper over the SQL-owned schema in `Migrations/`: it maps the registry tables in the
Postgres schema `scfd` on snake_case columns and never creates or alters a table (no EF migrations). It is internal;
consumers reach the store through the contract's brokers. Lanes that need other tables issue their own SQL.

| Maps (`Entities/`) | Table |
|---|---|
| `TenantEntity` · `ApiKeyEntity` · `CheckPolicyEntity` · `PipelineEntity` · `ScheduleEntity` | `scfd.tenants` · `api_keys` · `check_policies` · `pipelines` · `schedules` |
| [`ContentPublisherEntity`](../ContentPublishers/content-publishers.md) | `scfd.content_publishers` (088). The converter stores `OrganizationKey` as text bounded by `OrganizationKey.MaxLength` |
| [`ContentSourceEntity`](../Sources/sources.md) | `scfd.content_sources` (089). Pipelines reference `content_sources.id` |
| `ContentSourceSettingsEntity` | `scfd.content_source_settings`. Each source has at most one settings row |
| `CatalogRecordEntity` | `scfd.catalog_sources` |
| [`ContentSourceCategoryEntity`](../ContentSourceCategories/content-source-categories.md) and its closed generics, one per composed source | `scfd.content_source_categories`; table per hierarchy, mapped only when a host composes a source (below) |

- `AdvisoryLocks` names every advisory lock key (`AdvisoryLockKey`) and the statements derived from them; a new lock is
  declared there. The content package sync takes its lock through core's `AcquireTransactionLocksAsync` and keeps only
  its key. A stored function's lock stays in its SQL: `scfd:capture-partitions` in `scfd.ensure_capture_partitions`,
  which `LockCapturePartitions` waits for at boot.
- Hand-written SQL runs through the staged `NpgsqlConnectionExtensions`. `SqlExtensions` holds the pool lock and the
  fetch host lock a transaction takes; a fetch holds its host for the session, through `AcquireSessionLockAsync` on
  `AdvisoryLocks.FetchHost`. A host's lock has no command timeout either way.
- `StoreJson` writes and reads the jsonb columns in the SDK's wire shape, taking a data reader's column as bytes; `SnakeCaseEnum`
  maps an enum to the snake_case text the schema's CHECK constraints name. `StoredModelExtensions.WithoutNul` cleans a capture and a post
  envelope of U+0000 before they are stored.
- The context runs the be sdk's `AuditInterceptor`: an entity that is `IUpdatedTimeAuditable` gets `updated_at` on every
  save, an insert included, and an `ICreatedTimeAuditable` one gets `created_at` on insert. The publisher, source,
  settings and category entities are both. `ExecuteUpdate` and SQL skip it, so each sets `updated_at` itself, and a SQL
  insert of one states both times.
- Category bindings on the content packages contribute the mapped source keys and enum types. A host can also
  call `AddScfdContentSourceCategories<TExternal>(source)` to register a mapping directly. Without contributions
  EF omits the category hierarchy. Otherwise `ScfdDbContext` maps the abstract
  `ContentSourceCategoryEntity` root (`ToTable`, key, `ContentSourceKey` converter, the discriminator) and applies each
  (`ContentSourceCategoryEntityConfiguration<TExternal>`: `External` to `external_key` through `ScfdValueConverters.Text`;
  no internal category is stored). `ScfdModelCacheKeyFactory` keys EF's model cache by
  the context type and the contributions' keys and enums, so hosts with different sources or enums in one process do not share a model.
  A key with two enums, or an enum under two keys, throws at registration and at model build (`ScfdModelContributions`);
  `CategoriesOf<TExternal>()` reads one source's rows by its key, since EF omits the discriminator filter when one source
  is composed. The entity's doc: `engineering/development/source-categories.md` § The category entity.
- `ScfdValueConverters.Text<TEnum>()` is the one converter from an enum to its snake_case text (`SnakeCaseEnum`); the context and the
  category configuration both use it. A text that names no member throws `InvalidOperationException`.
- `ScfdEnumMappings` maps the native enum types (054) on the module's data source and on EF; those columns take no
  converter. Core's `CaseStyleNameTranslator` names their labels in the same snake_case.
- A raw-SQL read shape that is not a table row (a join, a count, a computed column) lives in a `ReadProjections/`
  folder beside the repository that reads it (`Sources/ReadProjections/`): an `internal sealed record` of data only,
  named `{Shape}ReadProjection`. It maps no table, so the table above does not list it.
- A lane that reads and writes its tables in hand-written SQL still names its table rows entities: `Subjects/Entities/`
  holds `SubjectEntity` and `OccurrenceEntity` (keyed, with the created and updated time traits; the SQL stamps both
  columns, the reads fill them) and `SubjectEventEntity` (keyed only, append-only). EF maps none of them, so the table
  above does not list them. Which occurrences a resolution or a merge added, changed or removed is the lane's
  `OccurrenceChanges`, not a flag on the entity.
- Two small folders beside it:
  - `Store/`: the runner that refuses the store of an earlier release (`StoreMigrationRunnerService`) and the boot self-test (`StoreSelfTest`, `StoreProbe`), run by `ScfdStoreStartupExtensions`. Before
    migrating it reads the server version, the database encoding, whether `pg_trgm` is available and that the
    `search_path` reaches an installed one; after, it checks that trigrams see Cyrillic and that no event feed stores a
    transaction number from `pg_snapshot_xmax` up, as a restored dump does. It reads one index entry of
    `subject_events` and one per subscription. A failure, such as a server older than PostgreSQL 19, stops boot.
  - `ApiKeys/`: `ModuleApiKeyRepository` answers core's API key scheme from `scfd.api_keys` (joined to
    `scfd.tenants`) and the configured operator key, and stamps a key's `last_used_at`.

- `SnakeCaseEnum.ReadStored` reads leniently: the snake_case form, or in a row an older writer left the member's own name (`RateLimited`);
  text naming neither, comma-separated names included, and null text read as no value.
- `StoreJson` keeps a jsonb column reading as its API model does.
- `VerifyScfdStoreAsync` checks the store without changing it; a deployed host calls it after the migration-level check, and
  a host verb asks the same checks.

## Content repositories

`ScfdModuleServiceCollectionExtensions.AddScfd` wires each feature's repository and validator to
`ScfdDbContext`. The EF configurations live in `Persistence/Configurations`, with the constraint and index names as
constants. The shared bases are staged for core ([range upserts by key](../../../to-extract/be/packages/Core/README.md#range-upserts-by-key)):
the settings repository extends `PostgresReadRepository<TEntity>` and keeps its own create and update; the publisher,
source and category ones extend `PostgresUpsertRangeRepository<TEntity, TKey>`, which adds the range upsert to it.

- The publisher, source and category repositories write only through `UpsertRangeAsync`, which the
  [startup sync](../ContentPackages/content-packages.md) alone calls. Each holds its own conflict check, upsert and
  readback SQL, and the category one the error of an unmapped source.
- A violated constraint becomes an error in an extension beside the table's errors, such as `ToContentPublisherError()`.
  It matches the SQLSTATE and the constraint's name; any other violation propagates. The startup sync uses the
  category one at its own commit, where the deferred route check runs.
- Pass detached proposals and refer to related rows by foreign key. Finish unrelated tracked changes first; a
  tracked row with a key of the range throws `InvalidOperationException`. The caller owns the transaction for a
  multi-repository operation.
- Validation checks the entire range before any write. An invalid, repeated or unmapped input and an identity
  change fail it, each as an indexed failure. Each outcome is `Inserted`, `Updated` or `Unchanged`; an update copies
  only the fields the repository permits, and an `Unchanged` row keeps its audit times.
- A read returns detached rows. Registration changes preserve row IDs. The publisher, source and category
  repositories expose no delete.
- [Repository conformance](../../../tests/Scfd.Tests.Integration/Repositories/ContentRepositoryConformance.cs)
  covers all three stores against PostgreSQL and, in the unit tier, their in-memory doubles. Integration tests
  cover transaction rollback, route transfers and settings ownership.

Pointers: the schema and its rules, `../Migrations/migrations.md`; the broker that writes the registry tables,
`../Registration/registration.md`.
