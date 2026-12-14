# Registration/

The registry over the module's store: tenants, API keys, sources, content publishers and pipelines with their
schedules. Form 1 of the contract's core broker; Client's `ApiRegistrationBroker` is Forms 2/3 over the same seam.

| Implements (Abstractions) | Over |
|---|---|
| `IRegistrationBroker` → `ModuleRegistrationBroker` (scoped, `AddScfd`) | `ScfdDbContext` (`Persistence/`) and the [publisher repository](../ContentPublishers/content-publishers.md) |
| `IContentSourceDeclarations` (internal; adds `DeclareContentSourceAsync` to `IContentPublisherDeclarations`), the same class | the same tables, for code inside the host; each declaration names a publisher declared in code, and a breach fails the provisioner's setup naming the source key and the rule |

- A source's pause and model mode are set by its declaration; declaring a held key again overwrites both, only for the publisher that filed it (another publisher gets `ContentSourceExists`; an unavailable or retired
  source keeps its state) and no route updates them. A source row no declaration owns keeps what it holds.
- No API creates a source: the contract has no register-source operation and no route carries one. Sources and their
  publishers come only from code in the host (the Ocharo and marketplace provisioners) through `IContentSourceDeclarations`,
  and every declaration names a publisher declared in code; one that names none is refused. A source package's own tests check
  its specs before it ships (`ContentSourceSpecChecks`, `ContentPublisherSpecChecks` and `ContentSourceRegistrationChecks`), so run
  time keeps only the database-state rules: the publisher exists, the key and address are not held and the retention class is
  seeded; the processing mode is checked in the package tests.

- Writes: `scfd.tenants`, `scfd.api_keys`, `scfd.content_source_settings`, `scfd.pipelines`, `scfd.schedules`
  (migration `001-baseline`) and `scfd.content_publishers` (`006-source-groups`, renamed by `088`). Reads only: the instance's `scfd.catalog_sources` (`019-source-catalog`), so an off catalog entry
  reads as turned off.
- SQL it issues beside the context: `SELECT … FOR UPDATE` on the source and the pipeline it updates. A pipeline
  update always takes `pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))` (the scheduler's gate) first, so a
  cadence edit cannot race a frozen run; declaring a held source takes it too, so a pause cannot race a new run.
- `RegistrationRules` holds the pure normalization and validation (no store access); `PipelineRules` ties a pipeline
  to its source; `RegistrationMapper` maps rows to the contract's models; `ContentSourceSectionRegistration` registers an
  adapter's sections as dormant pipelines when a source is created and backfills existing sources.
- The suite `RegistrationBrokerConformance` (`packages/Testing`) runs against this broker, the Client and the fake in
  `Scfd.Tests.Conformance`.
- The in-host declaration is shared by the module and the fake and no broker contract carries it, so the client has no
  conformance form.

- `RegistrationRules`: each rule returns the error for the first problem it finds, or null; a source's address is not
  normalized and the registry stores the declared one.
- Declaration gate: `publisher-naming` is held where the broker resolves the specification's publisher key
  (`PublisherNotDeclared`). `ContentSourceRegistrationChecks` (package tests) checks the processing mode; the retention class is left to the store's retention policies: the
  declaration path refuses an unseeded class when it writes the row.
- Pipeline rules: `ValidatePipeline` checks the display name, `ValidateSchedules`, `ValidateStepOverrides` and
  `ValidateLimits`; a schedule's first slot is computed from `now`, the system clock when null, and a disabled row is
  checked as if enabled. `ValidateSchedules` checks schedulable kinds, one row per kind, the spec each mode needs, a
  known zone and a first slot for every row that is not manual; `ValidateFirstSlot` refuses a row the scheduler could
  compute no slot for, such as a cron that never names a time inside its daily window, or a date that never occurs.
- `MergeLimits` replaces each stored limit with the stated one, and a stated maximum of pages must be 1 to
  `PipelineConstants.MaxPagesOnUpdate`; `CanonicalScopeKey` is `*` for the whole source, else the normalized URL and the
  parameters sorted by name, query-encoded; `NormalizeScopeUrl` lowercases the scheme and host, drops the default port
  and the fragment and sorts the query by name.

Pointers: the contract, `engineering/architecture/contract.md`; the schema, `../Migrations/migrations.md`; the HTTP
operations that call this broker, `../ApiOperations/api-operations.md`.
