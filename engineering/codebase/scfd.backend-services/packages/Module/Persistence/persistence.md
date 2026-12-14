# Persistence/

`ScfdDbContext` is a pure mapper over the SQL-owned schema in `Migrations/`: it maps the registry tables in the
Postgres schema `scfd` on snake_case columns and never creates or alters a table (no EF migrations). It is internal;
consumers reach the store through the contract's brokers. Lanes that need other tables issue their own SQL.

| Maps (`Entities/`) | Table |
|---|---|
| `TenantEntity` · `ApiKeyEntity` · `CheckPolicyEntity` · `ContentSourceSettingsEntity` · `PipelineEntity` · `ScheduleEntity` | `scfd.tenants` · `api_keys` · `check_policies` · `content_source_settings` · `pipelines` · `schedules` (`001-baseline`) |
| `ContentPublisherEntity` (the `Sources.Aggregates` entity, not one of `Entities/`) | `scfd.content_publishers` (`006-source-groups`, renamed by `088`); `ScfdDbContext` maps its `OrganizationKey` to the text `key` column with a value converter and `OrganizationKey.MaxLength`, so no migration |
| `CatalogRecordEntity` | `scfd.catalog_sources` (`019-source-catalog`) |
| `ContentSourceCategoryEntity` and its closed generics (`Eca.Aggregates`), one per composed source | `scfd.content_source_categories` (`086-content-source-categories`); table per hierarchy, mapped only when a host composes a source (below) |

- `AdvisoryLocks` holds every advisory lock key and statement; a new lock is declared there.
- `SqlExtensions` is the one helper for hand-written SQL: parameterized commands on a connection and the pool lock.
- `StoreJson` writes and reads the jsonb columns in the SDK's wire shape; `SnakeCaseEnum` maps an enum to the
  snake_case text the schema's CHECK constraints name.
- The context runs the be sdk's `AuditInterceptor`: an entity that is `IUpdatedTimeAuditable` (`ContentSourceSettingsEntity`,
  `ContentPublisherEntity`) gets `updated_at` on every save, an insert included, and an `ICreatedTimeAuditable` one
  (`ContentPublisherEntity`) gets `created_at` on insert. `ExecuteUpdate` and SQL skip it, so each sets `updated_at` itself,
  and a SQL insert of a publisher states both times.
- Source categories are composed in, not fixed: a host calls `AddScfdContentSourceCategories<TExternal>(source)` (`AddScfdListingContentSources` does it
  for OLX), which registers an `IScfdModelContribution`; `ScfdDbContext` takes them all and, when there is one (with none nothing is mapped: an abstract root with no derived type cannot be materialized), maps the abstract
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
    migrating it reads the database encoding and whether `pg_trgm` is available; after, it checks that trigrams see
    Cyrillic. A failure stops boot.
  - `ApiKeys/`: `ModuleApiKeyRepository` answers core's API key scheme from `scfd.api_keys` (joined to
    `scfd.tenants`) and the configured operator key, and stamps a key's `last_used_at`.

- `SnakeCaseEnum` reads leniently: the snake_case form, or in a row an older writer left the member's own name (`RateLimited`);
  text naming neither, comma-separated names included, and null text read as no value.
- `ScfdDbContext` maps the registry tables, and each lane maps the tables it owns as it lands; `StoreJson` keeps a jsonb column
  reading as its API model does.
- `VerifyScfdStoreAsync` checks the store without changing it; a deployed host calls it after the migration-level check.

Pointers: the schema and its rules, `../Migrations/migrations.md`; the broker that writes the registry tables,
`../Registration/registration.md`.
