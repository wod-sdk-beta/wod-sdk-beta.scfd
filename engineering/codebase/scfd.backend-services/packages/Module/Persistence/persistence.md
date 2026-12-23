# Persistence/

`ScfdDbContext` is a pure mapper over the SQL-owned schema in `Migrations/`: it maps the registry tables in the
Postgres schema `scfd` on snake_case columns and never creates or alters a table (no EF migrations). It is internal;
consumers reach the store through the contract's brokers. Lanes that need other tables issue their own SQL.

| Maps (`Entities/`) | Table |
|---|---|
| `TenantEntity` · `ApiKeyEntity` · `CheckPolicyEntity` · `PipelineEntity` · `ScheduleEntity` | `scfd.tenants` · `api_keys` · `check_policies` · `pipelines` · `schedules` (`001-baseline`) |
| [`ContentPublisherEntity`](../ContentPublishers/content-publishers.md) | `scfd.content_publishers` (088). The converter stores `OrganizationKey` as text bounded by `OrganizationKey.MaxLength` |
| [`ContentSourceEntity`](../Sources/sources.md) | `scfd.content_sources` (089). Pipelines reference `content_sources.id` |
| `ContentSourceSettingsEntity` | `scfd.content_source_settings` (090). Each source has at most one settings row |
| `CatalogRecordEntity` | `scfd.catalog_sources` (`019-source-catalog`) |
| [`ContentSourceCategoryEntity`](../ContentSourceCategories/content-source-categories.md) and its closed generics, one per composed source | `scfd.content_source_categories` (`086-content-source-categories`); table per hierarchy, mapped only when a host composes a source (below) |

- `AdvisoryLocks` holds every advisory lock key and statement; a new lock is declared there. A lock taken through the
  SDK's `AcquireTransactionLocksAsync` keeps only its key in `AdvisoryLocks`. A stored function's lock stays in its SQL:
  `scfd:capture-partitions` in `scfd.ensure_capture_partitions`, which `LockCapturePartitions` waits for at boot.
- `SqlExtensions` is the one helper for hand-written SQL: parameterized commands on a connection, the pool lock and the
  fetch host lock. Take a host's lock through `LockFetchHostAsync` alone: its wait has no command timeout.
- `StoreJson` writes and reads the jsonb columns in the SDK's wire shape; `SnakeCaseEnum` maps an enum to the
  snake_case text the schema's CHECK constraints name.
- The context runs the be sdk's `AuditInterceptor`: an entity that is `IUpdatedTimeAuditable` (`ContentSourceSettingsEntity`,
  `ContentPublisherEntity`) gets `updated_at` on every save, an insert included, and an `ICreatedTimeAuditable` one
  (`ContentPublisherEntity`) gets `created_at` on insert. `ExecuteUpdate` and SQL skip it, so each sets `updated_at` itself,
  and a SQL insert of a publisher states both times.
- Category bindings on the content packages contribute the mapped source keys and enum types. A host can also
  call `AddScfdContentSourceCategories<TExternal>(source)` to register a mapping directly. Without contributions
  EF omits the category hierarchy. Otherwise `ScfdDbContext` maps the abstract
  `ContentSourceCategoryEntity` root (`ToTable`, key, `ContentSourceKey` converter, the discriminator) and applies each
  (`ContentSourceCategoryEntityConfiguration<TExternal>`: `External` to `external_key` through `ScfdValueConverters.Text`;
  no internal category is stored). `ScfdModelCacheKeyFactory` keys EF's model cache by
  the context type and the contributions' keys and enums, so hosts with different sources or enums in one process do not share a model.
  A key with two enums, or an enum under two keys, throws at registration and at model build (`ScfdModelContributions`);
  `CategoriesOf<TExternal>()` reads one source's rows by its key, since EF omits the discriminator filter when one source is composed. The entity's
  doc: `engineering/development/source-categories.md` § The category entity.
- `ScfdValueConverters.Text<TEnum>()` is the one converter from an enum to its snake_case text (`SnakeCaseEnum`); the context and the
  category configuration both use it.
- `ScfdEnumMappings` maps the native enum types (054) on the module's data source and on EF; those columns take no
  converter.
- A raw-SQL read shape that is not a table row (a join, a count, a computed column) lives in a `ReadProjections/`
  folder beside the repository that reads it (`Posts/`, `Delivery/`, `Sources/`, `Subjects/`): an `internal sealed
  record` of data only, named `{Shape}ReadProjection`. It maps no table, so the table above does not list it.
- A lane that reads and writes its tables in hand-written SQL still names its table rows entities: `Subjects/Entities/`
  holds `SubjectEntity` and `OccurrenceEntity` (keyed, with the created and updated time traits; the SQL stamps both
  columns, the reads fill them) and `SubjectEventEntity` (keyed only, append-only). EF maps none of them, so the table
  above does not list them. Which occurrences a resolution or a merge added, changed or removed is the lane's
  `OccurrenceChanges`, not a flag on the entity.
- Two small folders beside it:
  - `Store/`: the boot self-test (`StoreSelfTest`, `StoreProbe`), run by `ScfdStoreStartupExtensions`. Before
    migrating it reads the server version, the database encoding and whether `pg_trgm` is available; after, it checks
    that trigrams see Cyrillic. A failure, such as a server older than PostgreSQL 19, stops boot.
  - `ApiKeys/`: `ModuleApiKeyRepository` answers core's API key scheme from `scfd.api_keys` (joined to
    `scfd.tenants`) and the configured operator key, and stamps a key's `last_used_at`.

- `SnakeCaseEnum` reads leniently: the snake_case form, or in a row an older writer left the member's own name (`RateLimited`);
  text naming neither, comma-separated names included, and null text read as no value.
- `ScfdDbContext` maps the registry tables, and each lane maps the tables it owns as it lands; `StoreJson` keeps a jsonb column
  reading as its API model does.
- `VerifyScfdStoreAsync` checks the store without changing it; a deployed host calls it after the migration-level check.

## Content repositories

`ScfdModuleServiceCollectionExtensions.AddScfd` wires each feature's repository and validator to
`ScfdDbContext`. The EF configurations live in `Persistence/Configurations`. The shared read implementation is
[`PostgresContentRepository<TEntity>`](Repositories/PostgresContentRepository.cs). The publisher, source and category
repositories add [`PostgresContentUpsertRepository`](Repositories/PostgresContentUpsertRepository.cs); the settings
repository keeps its own create and update.

- The publisher, source and category repositories write only through `UpsertRangeAsync`, which the
  [startup sync](../ContentPackages/content-packages.md) alone calls. One call is one `NpgsqlBatch`: a conditional
  `INSERT .. ON CONFLICT`, then a readback of every written key. It joins the caller's transaction, else opens its own.
- Pass detached proposals and refer to related rows by foreign key. Finish unrelated tracked changes first; a
  tracked row with a key of the range throws `InvalidOperationException`. The caller owns the transaction for a
  multi-repository operation.
- Validation checks the entire range before any write. An invalid, repeated or unmapped input and an identity
  change fail it, each as an indexed failure. Each outcome is `Inserted`, `Updated` or `Unchanged`; an update copies
  only the fields the repository permits, and an `Unchanged` row keeps its audit times.
- A read returns detached rows. Registration changes preserve row IDs. The publisher, source and category
  repositories expose no delete.
- [Repository conformance](../../../tests/Scfd.Tests.Integration/Repositories/ContentRepositoryConformance.cs)
  covers all three stores against PostgreSQL. Integration tests cover transaction rollback, route transfers
  and settings ownership.

Pointers: the schema and its rules, `../Migrations/migrations.md`; the broker that writes the registry tables,
`../Registration/registration.md`.
