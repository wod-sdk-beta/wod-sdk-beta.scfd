# Registration/

The registry over the module's store: tenants, API keys, sources, content publishers and pipelines with their
schedules. Form 1 of the contract's core broker; Client's `ApiRegistrationBroker` is Forms 2/3 over the same seam.

| Implements (Abstractions) | Over |
|---|---|
| `IRegistrationBroker` → `ModuleRegistrationBroker` (scoped, `AddScfd`) | `ScfdDbContext` (`Persistence/`) and the [publisher repository](../ContentPublishers/content-publishers.md), for reads |

- A source's status and model mode are not set here: the startup sync seeds a new source's settings with the configured default
  mode, and an operator's mode change is `IContentSourceModeService`'s (below). A source row no loaded package names keeps
  what it holds.
- No API creates a source: the contract has no register-source operation and no route carries one. Sources and their
  publishers come only from the [startup sync](../ContentPackages/content-packages.md) of the content packages the host loads,
  through the repositories' `UpsertRangeAsync`; the Ocharo and marketplace provisioners look the stored source up by key among
  the sources the host's last sync accepted (`EligibleContentSources`) and answer `Conflict` for one that is not. A source package's
  own tests check its specs before it ships (`ContentSourceSpecChecks`, `ContentPublisherSpecChecks` and
  `ContentSourceRegistrationChecks`), so the database-state rules are the sync's: the publisher is stored, the key and address are not held
  and the retention class is seeded.
- `IContentSourceModeService` (internal, `Sources/Services`) updates only a source's model processing mode and
  `updated_at`, in one statement without the scheduler lock: a processing run reads the mode again when it executes.
  Setup calls it when `modelProcessing` is asked, and a source without settings answers `NotFound`.

- Writes: `scfd.tenants`, `scfd.api_keys`, `scfd.pipelines` and `scfd.schedules` (migrations `001-access` and `006-pipelines`), and a new
  source's `scfd.content_source_settings` row (`ScfdContentPackageSyncHook`). Reads only: `scfd.content_publishers`
  and the instance's `scfd.catalog_sources`, so an off
  catalog entry reads as turned off.
- SQL it issues beside the context: `SELECT … FOR NO KEY UPDATE` on the pipeline it updates (a finished work item holds
  the row's key until it commits). A pipeline update always takes
  `pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))` (the scheduler's gate) first, so a cadence edit cannot race
  a frozen run.
- Every write that can add a pipeline takes the posts lock before it locks or writes a pipeline row: a declaration and the
  plan sync. `NewPipelines.SaveAsync` saves the new rows and gives each new pipeline its source's
  imported links (`Delivery/delivery.md`), in the same transaction.
- An update with a check schedule also takes the posts lock, after the scheduler's and before the pipeline row, and a check
  schedule added or turned on writes `scfd.post_links.check_capability` (`Posts/posts.md`).
- The pipelines of a planned source come from its adapter's plan: `PipelinePlanRules` checks the plans and `PipelinePlanSyncService`
  writes them in the startup sync ([pipeline plans](../ContentPackages/content-packages.md#pipeline-plans)).
  `PipelineModel.TargetKey` names the target; an update that would change such a pipeline's scope key answers `Conflict`.
- A scope's parameter names and values are stored trimmed, as its key reads them. Two names that trim to one are refused, and
  so is the name `url`, under which the key writes the scope's URL. An update that states the stored scope again leaves it
  unchecked and unwritten, so a row stored before these rules can still be renamed or turned off.
- `scfd.schedules.turned_off_at` records when an operator turned a row off. Turning the row on clears it.
  - A write that names one row says what the operator wants, so it sets the time whenever it leaves the row off, also for a row
    that was off or missing: `IPipelineScheduleService.ChangeAsync` (`pipelines schedule`) and a stage save. The first time stays.
  - A pipeline update repeats every row, so an off row in it can be a copy. It sets the time only for a row that was on and that
    it states off or omits, and keeps a time that is set.
  - Auto-off, a declaration, the startup sync and the startup stage seeds never set it, so a planned row nobody touched has none.
  - The product setups read it as `ScheduleModel.TurnedOffAtUtc` and leave such a row off. A stage seed leaves the whole row as stored.
- The input rules are the validators of `packages/Validation` ([request validation](../../Abstractions/Errors/validation.md)); `RegistrationRules`
  runs them for code without a container and merges limits; `RegistrationMapper` maps rows to the
  contract's models. An adapter's sections add no pipeline of their own: a source's pipelines come from its plan or from a
  declaration.
- A declaration without a name gets one when its scope's URL is a section the adapter lists: the source's name and the section's
  English label (`Afisha · Theatre`), with the language where two sections share a label. It is stored, so it never follows the
  reader's language. Any other pipeline stays unnamed (`PipelineNames`).
- The suite `RegistrationBrokerConformance` (`packages/Testing`) runs against this broker, the Client and the fake in
  `Scfd.Tests.Conformance`.

- A refused request names every broken field with its first broken rule; a source's address is not normalized and the
  registry stores the declared one.
- Source gate: `ContentSourceRegistrationChecks` (package tests) checks the processing mode and the robots and capability
  policies; the publisher is held by the source range (`PublisherNotStored`), and the retention class is left to the store's
  retention policies: the sync fails when it seeds an unseeded class.
- Pipeline rules: `PipelineDeclarationValidator` and `PipelineUpdateValidator` share the rules of the scope, the schedules and the
  limits. `ScheduleDeclarationValidator` checks a schedulable kind, the spec the mode needs, a known zone, the stage settings of
  the kind and a first slot for every row that is not manual, computed from the clock's now as if the row were enabled:
  `IPipelineCapabilities.HasSlot` refuses a row the scheduler could compute no slot for, such as a cron that never names a time
  inside its daily window, or a date that never occurs. The list holds one row per kind, and capture never beside a live stage.
- An update is judged by what it changes: a scope stated again as stored is not judged, and a row that leaves the switch of a
  turned-off stage out counts as off.
- An adapter's own rules (`IContentSourcePipelineValidator`) are checked on a declaration and on an update that changes the scope
  or a limit, so a stored scope its adapter no longer takes can still be renamed or turned off.
- `MergeLimits` replaces each stored limit with the stated one; a declaration and an update take the same bounds.
  `PipelineScopes.KeyOf` is `*` for the whole source, else the normalized URL and the parameters sorted by name, query-encoded;
  `NormalizeUrl` lowercases the scheme and host, drops the default port and the fragment and sorts the query by name.

Pointers: the contract, `engineering/architecture/contract.md`; the schema, `../Migrations/migrations.md`; the HTTP
operations that call this broker, `../ApiOperations/api-operations.md`.
