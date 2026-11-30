# Registration/

The registry over the module's store: tenants, API keys, containers, sources, source groups and pipelines with their
schedules. Form 1 of the contract's core broker; Client's `ApiRegistrationBroker` is Forms 2/3 over the same seam.

| Implements (Abstractions) | Over |
|---|---|
| `IRegistrationBroker` → `ModuleRegistrationBroker` (scoped, `AddScfd`) | `ScfdDbContext` (`Persistence/`) on the registry tables below |

- Writes: `scfd.tenants`, `scfd.api_keys`, `scfd.containers`, `scfd.sources`, `scfd.pipelines`, `scfd.schedules`
  (migration `001-baseline`) and `scfd.source_groups` (`006-source-groups`). Reads only: the seeded
  `scfd.check_policies` and the instance's `scfd.catalog_sources` (`019-source-catalog`), so an off catalog entry
  reads as turned off.
- SQL it issues beside the context: `SELECT … FOR UPDATE` on the source and the pipeline it updates. A pipeline
  update always takes `pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))` (the scheduler's gate) first, so a
  cadence edit cannot race a frozen run; a source update takes it only when the update carries a pause value or a
  model-processing mode (`ModuleRegistrationBroker.UpdateSourceAsync`), so a pause cannot race a new run; `UPDATE scfd.source_groups SET short_name …`; the group lookup by
  `lower(name)` the unique index uses.
- `RegistrationRules` holds the pure normalization and validation (no store access); `PipelineRules` ties a pipeline
  to its source; `RegistrationMapper` maps rows to the contract's models; `SourceSectionRegistration` registers an
  adapter's sections as dormant pipelines when a source is created and backfills existing sources.
- The suite `RegistrationBrokerConformance` (`packages/Testing`) runs against this broker, the Client and the fake in
  `Scfd.Tests.Conformance`.

Pointers: the contract, `engineering/architecture/contract.md`; the schema, `../Migrations/migrations.md`; the HTTP
operations that call this broker, `../ApiOperations/api-operations.md`.
