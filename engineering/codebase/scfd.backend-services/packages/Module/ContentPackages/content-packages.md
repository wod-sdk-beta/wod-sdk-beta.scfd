# Content packages

[ECA](../../../to-extract/eca/eca.md) supplies the portable `ContentPackageDeclaration`. Each package declares
publishers, sources and optional `ContentSourceCategoryBinding` entries. SCFD owns the store and synchronization.
[SourceCollection.Aggregates](../../SourceCollection.Aggregates/README.md) defines the stored rows, repository
interfaces and validators. The Module implements the repositories and coordinates the transaction.

The [composition rules](Validators/ContentPackageCompositionRules.cs) check the registered declarations as one
set and run before flattening, Files or any write. One `ValidationError` lists every problem. Each declaration
declares exactly one publisher, its sources name that publisher and its bindings name its own sources. Two
distinct declarations never claim one publisher key or declare one source key, even with identical values.
The registered [pipeline plans](#pipeline-plans) are checked right after the packages, also on a host with no package.
A source binds at most one enum, under one category set key (`DuplicateKey`), and an enum belongs to one
source. The same declaration instance registered twice counts once. Package tests keep the spec, logo, URL and enum-route checks.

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

1. `ContentPackageCompositionRules.Validate` checks the snapshot, then `PipelinePlanRules.Validate` the registered
   pipeline plans and `SourceReaderRules.Validate` the [reader bindings](../Engine/engine.md#reader-binding). A broken rule stops
   the sync at the `Composition` stage, before Files and before any SQL.
2. With no declaration the sync publishes an empty eligible set and succeeds. It calls no Files broker, opens no
   transaction and runs no hook.
3. `UploadLogosAsync` runs outside the transaction. Before any Files call it refuses a declared logo that is no SVG
   or that the ECA allow-list (`LogoChecks`) fails. It keeps a stored file only when Files serves it: ready, public,
   unexpired and with bytes that read back as declared; a file Files holds deleted is restored first. It uploads for a new publisher, a
   different hash, a file Files reports as `FileNotFound` and a file it cannot serve. The upload's idempotency key is the
   publisher key, the hash and, for a replacement, the id it replaces. The answered file passes the same checks, and one
   with another SHA-256 stops the sync with nothing restored. So does an uploaded file Files does not serve, after one
   more upload for a new publisher. Any other lookup, read, restore or upload failure stops the sync at the `Logos` stage
   and uploads nothing more, and so does a call without an answer within `ScfdModuleOptions.SyncFilesTimeout`; the
   caller's own cancellation stays one. An upload survives a later rollback.
4. The coordinator begins the transaction on `ScfdDbContext` and takes the sync lock through the SDK's transaction
   locks before the first range. The lock has one holder per database until commit or rollback.
5. Each vector's `SyncAsync` builds one row per declaration, in declaration order, and upserts the range once through
   `ContentRangeOutcomes`, with atomic validation and writing. A row no declaration names is never written. The sync
   reads nothing back, since the range answers with each input's stored id and action. A vector with nothing declared
   makes no call.
6. Publishers come first, then their [texts in other languages](../ContentPublishers/content-publishers.md#startup-sync). Each source takes its publisher's stored id and key from the accepted publisher map,
   unchanged publishers included; a candidate id is a proposal only. Each category is built from the accepted source,
   a copy that holds the stored id, for every member; a retired member without a route is left out.
7. The hooks' `OnAppliedAsync` seeds default settings for inserted sources only, then checks in one query that
   every accepted source has a settings row. A stored source without one fails the sync at the `Settings` stage.
8. `PipelinePlanSyncService` writes the [pipeline plans](#pipeline-plans), last, because the adapters read the settings
   step 7 seeds. A target it cannot apply fails the sync at the `PipelinePlans` stage.
9. The coordinator commits. The server can reject the commit for the deferred route constraint of two
   categories of one source: that is a `Commit` stage failure. A commit whose acknowledgement is lost is logged
   once as an unknown outcome and its exception propagates; the stored rows are reconciled by key before a replay.
10. After the commit the accepted source ids are published to `EligibleContentSources` and the summary is returned.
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
`Sources`, `Categories`, `Settings`, `PipelinePlans` or `Commit`), the source and publisher key when known, the
originating range's `RangeWriteFailureModel` list and, outside a range, the typed cause. Its type comes from the cause and
its message names the stage only. It carries no metadata. A range input position maps back to its declared key through the
range's ordered inputs. [Startup sync](../../../../../sources.md#startup-sync) lists the log event.

## Pipeline plans

A source's adapter declares its shared collection as one [`PipelinePlanDeclaration`](../../Abstractions/README.md#pipeline-plans),
registered beside its broker. Only this step writes the pipelines, limits and cadence of a planned source;
no product setup does. Each target is one `scfd.pipelines` row, found by `(content_source_id, target_key)`, and one
`scfd.schedules` row per operation. `plan` holds the target as last applied, so a stored value that differs from it is
an operator's.

| Stored row | Written |
|---|---|
| none | the pipeline, `active`, with the declared name, URL, limits, key and plan; one schedule per operation, off |
| a pipeline without a key that starts from the target's URL (adoption) | key, plan, name and limits; missing schedules, off; its own schedules, id, history and subscriptions stay |
| the plan differs from the declaration | the URL and plan; the name, each limit and each cadence only where the row still holds the former declared value |
| the plan equals the declaration | nothing |

- The sync never writes a switch: a pipeline's pause, a schedule's `is_enabled`, a stage's options, the auto-off fields. Plan
  rows start off, and an operator or a setup's `--schedules` turns them on.
- An operation the plan no longer declares keeps its row, switch and history. A row that still holds the former declared
  cadence turns manual and loses its next slot; one an operator gave another cadence stays, and a setup's `--schedules`
  does not turn it on. An operation the plan declares again gives a manual row the declared cadence and leaves an operator's.
- An operator changes a name, a limit or a cadence through `UpdatePipelineAsync`, and it survives every start and every later
  declaration. Setting the declared value again returns the row to the plan. The URL is the plan's: an update that moves a
  planned pipeline to another scope answers `Conflict`.
- Adoption keeps the stored cadence. An operator's edit cannot be told from a value an old setup wrote, so two databases older
  than the plans can collect one target at different cadences until an operator sets the declared one.
- These fail the sync, with their code in event `2103`: a URL another pipeline of the source keeps (`RouteTaken`; a target
  that starts from another URL in the same plan gives its own up, so two targets may exchange them), a new selection
  under a stored key (`SelectionChanged`), a new key whose selection a stored target that the plan dropped already holds
  (`SelectionTaken`), an operation the source's reader has no steps for (`UnsupportedOperation`), a step
  of it no broker runs (`MissingStep`), a URL or limits the adapter
  refuses (`RefusedByAdapter`), a plan whose source no reader is bound to (`NoAdapter`).
- A target no loaded plan declares any more keeps its rows and runs under its switch, and a setup's `--schedules` turns none
  of them on. One warning per start (`2106`) counts such targets and names the first ten; a host without a reader for the source collects nothing and warns about nothing.
- The step takes the scheduler's lock, then the posts lock, then the source's pipeline rows in the order of their ids, after
  the source rows are written. It cannot deadlock with a holder of the scheduler's lock while none of them writes
  `content_publishers`, `content_sources` or `content_source_categories`; `PipelinePlanLockTests` runs each holder beside a
  waiting sync. A host with no plan takes neither lock.
- The posts lock comes before any pipeline row because a capture's save and a finished work item name the same rows under it.
  The rows are locked `FOR NO KEY UPDATE`: a run that is queued or ends holds their key until it commits.
- A target that moves to another URL still takes its row's full lock, since `scope_key` is in a unique constraint. The step
  makes the source's stored links checkable before it, as a finished reading holds its link and then names its pipeline. So
  the sync waits for a finished item, or the item for it, never both (`Engine/engine.md` § Scheduling, `PipelineLockOrderTests`).
- A pipeline the step adds gets the source's imported posts in the same transaction (`Delivery/delivery.md`). Each start makes
  a planned source's stored links checkable when one of its pipelines has a check schedule, so links left unchecked while
  nothing could check the source are repaired (`Posts/posts.md`).
- `DeclarePipelineAsync` takes the posts lock and no scheduler lock, so it and the sync run one after the other: a planned URL
  it declared first is adopted, and one the sync wrote first answers it with a `Conflict`.

## Identity and updates

A row says what is stored. [`EligibleContentSources`](../Sources/Services/EligibleContentSources.cs), held in memory per
host and published after the commit, says what this host may run. No stored column does.

| Feature | Stable identity | Allowed changes |
|---|---|---|
| [Publisher](../ContentPublishers/content-publishers.md) | Organization key | Name, description and logo file |
| [Source](../Sources/sources.md) | Source key, publisher ID and key, platform and URL | Name and read method |
| [Category](../ContentSourceCategories/content-source-categories.md) | Source ID and key, external enum member; the source keeps one category set key | Route |
| [Pipeline target](#pipeline-plans) | Source ID and target key | Name, URL, limits and cadence |

A registry writes only its own records. A publisher, source or category the loaded declarations do not name stays
exactly as stored and readable, with its timestamps, settings, operator switches, posts and history. Redeclaration
under the same identity reuses the stored ID. A changed publisher, platform or URL on a held source key, a
foreign parent or a publisher name another key holds fails the whole sync and rolls it back; no source is left as stored
while the rest commits. A source of another registry or a binding of another registry's source is rejected by
the composition rules, even when its row is stored.

[Unit tests](../../../tests/Scfd.Tests.Unit/ContentPackages) check each sync's range and counts against in-memory
repositories.
[Integration tests](../../../tests/Scfd.Tests.Integration/ContentPackages) exercise the combined transaction on PostgreSQL.
