# Registration/

The registry over the module's store: tenants, API keys, containers, sources, post publishers and pipelines with their
schedules. Form 1 of the contract's core broker; Client's `ApiRegistrationBroker` is Forms 2/3 over the same seam.

| Implements (Abstractions) | Over |
|---|---|
| `IRegistrationBroker` → `ModuleRegistrationBroker` (scoped, `AddScfd`) | `ScfdDbContext` (`Persistence/`) on the registry tables below |
| `IPostSourceDeclarations` (internal; adds `DeclarePostSourceAsync` to `IPostPublisherDeclarations`), the same class | the same tables, for code inside the host; each declaration passes the gates of `RegistrationRules.ValidateDeclaredPostSource` (`robots-ignore`: Obey required, `capability-policy`: shape check, `publisher-naming`: `Validation` or `NotFound`), and a breach fails the provisioner's setup naming the source key and the rule |

- No API creates a source: the contract has no register-source operation and no route carries one. Sources and their
  publishers come only from code in the host (the Ocharo and marketplace provisioners) through `IPostSourceDeclarations`,
  and every declaration names a publisher declared in code; one that names none is refused. `UpdatePostSourceAsync` and
  `PUT api/post-sources/{id}` change an existing source.

- Writes: `scfd.tenants`, `scfd.api_keys`, `scfd.containers`, `scfd.post_sources`, `scfd.pipelines`, `scfd.schedules`
  (migration `001-baseline`) and `scfd.post_publishers` (`006-source-groups`). Reads only: the seeded
  `scfd.check_policies` and the instance's `scfd.catalog_sources` (`019-source-catalog`), so an off catalog entry
  reads as turned off.
- SQL it issues beside the context: `SELECT … FOR UPDATE` on the source and the pipeline it updates. A pipeline
  update always takes `pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))` (the scheduler's gate) first, so a
  cadence edit cannot race a frozen run; a source update takes it only when the update carries a pause value or a
  model-processing mode (`ModuleRegistrationBroker.UpdatePostSourceAsync`), so a pause cannot race a new run; the group lookup by
  `lower(name)` the unique index uses.
- `RegistrationRules` holds the pure normalization and validation (no store access); `PipelineRules` ties a pipeline
  to its source; `RegistrationMapper` maps rows to the contract's models; `PostSourceSectionRegistration` registers an
  adapter's sections as dormant pipelines when a source is created and backfills existing sources.
- The suite `RegistrationBrokerConformance` (`packages/Testing`) runs against this broker, the Client and the fake in
  `Scfd.Tests.Conformance`.

Pointers: the contract, `engineering/architecture/contract.md`; the schema, `../Migrations/migrations.md`; the HTTP
operations that call this broker, `../ApiOperations/api-operations.md`.
