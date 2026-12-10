# Registration/

The registry over the module's store: tenants, API keys, sources, post publishers and pipelines with their
schedules. Form 1 of the contract's core broker; Client's `ApiRegistrationBroker` is Forms 2/3 over the same seam.

| Implements (Abstractions) | Over |
|---|---|
| `IRegistrationBroker` → `ModuleRegistrationBroker` (scoped, `AddScfd`) | `ScfdDbContext` (`Persistence/`) and the [publisher repository](../PostPublishers/post-publishers.md) |
| `IPostSourceDeclarations` (internal; adds `DeclarePostSourceAsync` to `IPostPublisherDeclarations`), the same class | the same tables, for code inside the host; each declaration passes the gates of `RegistrationRules.ValidateDeclaredPostSource` (`robots-ignore`: Obey required, `capability-policy`: shape check, `publisher-naming`: `Validation` or `NotFound`), and a breach fails the provisioner's setup naming the source key and the rule |

- No API creates a source: the contract has no register-source operation and no route carries one. Sources and their
  publishers come only from code in the host (the Ocharo and marketplace provisioners) through `IPostSourceDeclarations`,
  and every declaration names a publisher declared in code; one that names none is refused. `UpdatePostSourceAsync` and
  `PUT api/post-sources/{id}` change an existing source.

- Writes: `scfd.tenants`, `scfd.api_keys`, `scfd.post_sources`, `scfd.pipelines`, `scfd.schedules`
  (migration `001-baseline`) and `scfd.post_publishers` (`006-source-groups`). Reads only: the instance's `scfd.catalog_sources` (`019-source-catalog`), so an off catalog entry
  reads as turned off.
- SQL it issues beside the context: `SELECT … FOR UPDATE` on the source and the pipeline it updates. A pipeline
  update always takes `pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))` (the scheduler's gate) first, so a
  cadence edit cannot race a frozen run; a source update takes it only when the update carries a pause value or a
  model-processing mode (`ModuleRegistrationBroker.UpdatePostSourceAsync`), so a pause cannot race a new run.
- `RegistrationRules` holds the pure normalization and validation (no store access); `PipelineRules` ties a pipeline
  to its source; `RegistrationMapper` maps rows to the contract's models; `PostSourceSectionRegistration` registers an
  adapter's sections as dormant pipelines when a source is created and backfills existing sources.
- The suite `RegistrationBrokerConformance` (`packages/Testing`) runs against this broker, the Client and the fake in
  `Scfd.Tests.Conformance`.
- The in-host declaration is shared by the module and the fake and no broker contract carries it, so the client has no
  conformance form.

- `RegistrationRules`: each rule returns the error for the first problem it finds, or null; a source's address is not
  normalized, the source validator refuses any address not in its exact form and the registry stores the declared one.
- Declaration gates (`ValidateDeclaredPostSource`): the removed registration handler refused only callers that were not
  operators; a declaration has no caller, so each gate keeps its declaration half -- `robots-ignore` reads inside
  `robots.txt` with no operator to waive it, `capability-policy` carries only a policy that passes
  `ValidateCapabilityPolicy`, `publisher-naming` is held where the broker resolves the specification's publisher key
  (`PublisherNotDeclared`); the tenant-bound refusal has nothing left to check, a declaration carries no tenant and no
  route takes one. `ValidatePostSource` leaves the retention class to the store's retention policies: the declaration
  path refuses an unseeded class when it writes the row.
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
