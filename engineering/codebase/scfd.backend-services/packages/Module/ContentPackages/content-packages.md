# Content packages

[ECA](../../../to-extract/eca/eca.md) supplies the portable `ContentPackageDeclaration`. Each package declares
publishers, sources and optional `ContentSourceCategoryBinding` entries. SCFD owns the store and synchronization.
[SourceCollection.Aggregates](../../SourceCollection.Aggregates/README.md) defines the stored rows, repository
interfaces and validators. The Module implements the repositories and coordinates the transaction.

The draft [range validator](../Validators/ContentUpsertRangeValidator.cs) runs the entity validators over
the original list. It rejects every occurrence of a repeated candidate ID or conflict key and retains the
input positions. The three current repositories still use their existing write methods.

The [composition rules](Validators/ContentPackageCompositionRules.cs) check the registered declarations as one
set and run before flattening, Files or any write. One `ValidationError` lists every problem. Each declaration
declares exactly one publisher, its sources name that publisher and its bindings name its own sources. Two
distinct declarations never claim one publisher key or declare one source key, even with identical values.
A source binds at most one enum and an enum belongs to one source. The same declaration instance registered
twice counts once. Package tests keep the spec, logo, URL and enum-route checks.

## Startup

`AddScfd()` registers the scoped repositories, validators, sync services and `ScfdContentPackageSyncHook`.
The host registers its complete package set (for example, `AddOlxContentPackage()`), `IFileStoreBroker`
and `IFileUploadsBroker`. After migration or store verification, the host calls
`SyncScfdContentPackagesAsync(cancellationToken)` before catalog reconciliation. This public extension creates
a scope, calls `IContentPackageSyncService.SyncAsync` and returns `Result<ContentPackageSyncSummary>`.

1. `UploadLogosAsync` checks the declared bytes against the stored SHA-256. An unchanged logo retains its
   Files ID. Uploads finish before the database transaction and survive a subsequent rollback.
2. [ContentPackageSyncService](Services/ContentPackageSyncService.cs) opens a transaction on `ScfdDbContext`.
   The hook takes the scheduler advisory lock in `OnBegunAsync` before planning.
3. Each service computes a plan without writing, then applies it. Publishers precede sources, then categories.
   The next plan can read the preceding writes.
4. `OnAppliedAsync` creates missing settings for `AddedContentSourceIds` before the coordinator commits.
   A failure before commit rolls back the database changes. A repeat with identical declarations writes no rows.

## Identity and updates

| Feature | Stable identity | Allowed changes |
|---|---|---|
| [Publisher](../ContentPublishers/content-publishers.md) | Organization key | Name, description, logo file and registration |
| [Source](../Sources/sources.md) | Source key, publisher ID and key, platform and URL | Name, read method and registration |
| [Category](../ContentSourceCategories/content-source-categories.md) | Source ID and key, external enum member | Route |

A missing publisher or source declaration sets `IsRegistered` to false. Redeclaration with the same identity
restores the original ID. A changed publisher, platform or URL on a held source key leaves that source as stored
and adds a `ContentSourceSyncConflict` to the summary. Other valid changes can commit. Category rows are retained.

[Unit tests](../../../tests/Scfd.Tests.Unit/ContentPackages) check the plans. [Integration tests](../../../tests/Scfd.Tests.Integration/ContentPackages)
exercise the combined transaction on PostgreSQL.
