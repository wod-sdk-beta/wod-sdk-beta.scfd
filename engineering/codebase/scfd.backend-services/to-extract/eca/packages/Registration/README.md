# WoD.Sdk.Beta.Be.Eca.Registration.ToExtract

The startup sync that writes the registered content packages' declarations (publishers, sources, category bindings)
into the ECA store through the ECA repositories (`AddEcaPersistence<TContext>()`).

## Use

- `services.AddEcaRegistration()`; the consumer also registers its packages (`AddOlxContentPackage()`, ...), the ECA
  repositories, one data session (`AddDataSession<TContext>()`) and the Files brokers (`IFileStoreBroker`, `IFileUploadsBroker`).
- Resolve `IContentPackageSyncService` in a scope and call `SyncAsync`; it returns a `ContentPackageSyncSummary`.
- Register an `IContentPackageSyncHook` to run inside the sync's transaction: `OnBegunAsync` before any read (take a
  lock), `OnAppliedAsync` after the writes (seed the consumer's own rows for `AddedContentSourceIds`).

## Rules

- One service per vector, each a pure diff (`PlanAsync`, no writes, returns a plan record) plus `ApplyAsync(plan)`.
- Publishers, by key: add; update name, description and logo; retire (`IsRegistered = false`) a stored row no package
  declares; restore a retired row declared again under its own id.
- Logos: `UploadLogosAsync` runs before the transaction and uploads only when the declared bytes' SHA-256 differs from
  the stored file's; an unchanged logo keeps the stored file id.
- Sources, by key: the same; name and read method may update. A changed publisher, platform or URL is a
  `ContentSourceSyncConflict` and the source stays as stored.
- Categories: per binding, one row per routed enum member; a changed route updates; rows are never deleted, so a
  retired member's row stays.
- The coordinator runs publishers, then sources, then categories in one unit (`session.BeginAsync` /
  `unit.CompleteAsync`); a failure rolls everything back. An unchanged run plans empty sets and writes nothing.
