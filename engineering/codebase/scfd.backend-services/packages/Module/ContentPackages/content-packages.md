# Content packages

[ECA](../../../to-extract/eca/eca.md) supplies the portable `ContentPackageDeclaration`. Each package declares
publishers, sources and optional `ContentSourceCategoryBinding` entries. SCFD owns the store and synchronization.
[SourceCollection.Aggregates](../../SourceCollection.Aggregates/README.md) defines the stored rows, repository
interfaces and validators. The Module implements the repositories and coordinates the transaction.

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
a scope, calls `IContentPackageSyncService.SyncAsync`, logs the one outcome and returns
`Result<ContentPackageSyncSummary>`. A failed result is returned, never thrown. An exception is logged once, by its
type alone, and propagates; a cancelled start logs nothing. Startup requires either to stop the host, and nothing
retries it.

[ContentPackageSyncService](Services/ContentPackageSyncService.cs) takes one snapshot of the registered
declarations, distinct by reference, and runs these steps in order:

1. `ContentPackageCompositionRules.Validate` checks the snapshot. A broken rule stops the sync at the
   `Composition` stage, before Files and before any SQL.
2. With no declaration the sync publishes an empty eligible set and succeeds. It calls no Files broker, opens no
   transaction and runs no hook.
3. `UploadLogosAsync` verifies each stored logo through Files, outside the transaction. It keeps the file when the
   SHA-256 matches, and restores it first when Files holds it deleted; the same applies to the file an idempotent
   upload answers with. It uploads for a new publisher, a different hash or a file Files reports as `FileNotFound`.
   Any other lookup failure or a failed upload stops the sync at the `Logos` stage and uploads nothing more. The
   upload's idempotency key is the publisher key plus the hash. An upload survives a later rollback.
4. The coordinator begins the transaction on `ScfdDbContext` and takes the sync lock through the SDK's transaction
   locks before the first range. The lock has one holder per database until commit or rollback.
5. Each vector's `SyncAsync` builds one row per declaration, in declaration order, and upserts the range once through
   `ContentRangeOutcomes`, with atomic validation and writing. A row no declaration names is never written. The sync
   reads nothing back, since the range answers with each input's stored id and action. A vector with nothing declared
   makes no call.
6. Publishers come first. Each source takes its publisher's stored id and key from the accepted publisher map,
   unchanged publishers included; a candidate id is a proposal only. Each category is built from the accepted source,
   a copy that holds the stored id, for every routed member including retired ones.
7. The hooks' `OnAppliedAsync` seeds default settings for inserted sources only, then checks in one query that
   every accepted source has a settings row. A stored source without one fails the sync at the `Settings` stage.
8. The coordinator commits. The server can reject the commit for the deferred route constraint of two
   categories of one source: that is a `Commit` stage failure. A commit whose acknowledgement is lost is logged
   once as an unknown outcome and its exception propagates; the stored rows are reconciled by key before a replay.
9. After the commit the accepted source ids are published to `EligibleContentSources` and the summary is returned.
   A failure or an exception anywhere publishes nothing and reports no counts.

A proposal's candidate id is a version 7 UUID of the clock's time. The repository stamps the row's times as it
writes. A candidate id already stored under another key is not mapped:
the primary key violation propagates as an exception.

## Counts

The range's action gives each count.

| Action | Count |
|---|---|
| `Inserted` | `Added`, and the id joins `AddedContentSourceIds` for a source |
| `Updated` | `Updated` |
| `Unchanged` | none; the id still joins the accepted ids and the parent maps |

An absent declaration writes nothing and counts nothing. When it returns, its key matches the stored row, which
counts as `Updated` or `Unchanged` like any other. Nothing is retired or restored.

## Failure

`ContentPackageSyncError` is the one failure at the sync boundary: the stage (`Composition`, `Logos`, `Publishers`,
`Sources`, `Categories`, `Settings` or `Commit`), the source and publisher key when known, the originating range's
`RangeWriteFailureModel` list and, outside a range, the typed cause. Its type comes from the cause and its message
names the stage only. It carries no metadata. A range input position maps back to its declared key through the
range's ordered inputs. [Startup sync](../../../../../sources.md#startup-sync) lists the log event.

## Identity and updates

A row says what is stored. [`EligibleContentSources`](../Sources/Services/EligibleContentSources.cs), held in memory per
host and published after the commit, says what this host may run. No stored column does.

| Feature | Stable identity | Allowed changes |
|---|---|---|
| [Publisher](../ContentPublishers/content-publishers.md) | Organization key | Name, description and logo file |
| [Source](../Sources/sources.md) | Source key, publisher ID and key, platform and URL | Name and read method |
| [Category](../ContentSourceCategories/content-source-categories.md) | Source ID and key, external enum member | Route |

A registry writes only its own records. A publisher, source or category the loaded declarations do not name stays
exactly as stored and readable, with its timestamps, settings, operator switches, posts and history. Redeclaration
under the same identity reuses the stored ID. A changed publisher, platform or URL on a held source key, a
foreign parent or a name another key holds fails the whole sync and rolls it back; no source is left as stored
while the rest commits. A source of another registry or a binding of another registry's source is rejected by
the composition rules, even when its row is stored.

[Unit tests](../../../tests/Scfd.Tests.Unit/ContentPackages) check each sync's range and counts against in-memory
repositories.
[Integration tests](../../../tests/Scfd.Tests.Integration/ContentPackages) exercise the combined transaction on PostgreSQL.
