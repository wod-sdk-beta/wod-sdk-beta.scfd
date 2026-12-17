# SCFD architecture review and v0.4 decisions

2026-12-17 · Local baseline `55c1fdc578e131c06a34b662ba86eb99715f819e`

**Make the target a first-class selection shared by collection, processing and delivery.** Keep one
durable engine. Registries describe targets in C# and implement the parts that understand a site.
First prove that a change to the execution plan leaves every consumer's selection intact.

| Read | Purpose |
|---|---|
| [Project map](project-map.md) | Reproduce the graph of 87 C# projects, 185 references, 23 test projects and 2 frontend workspaces. |
| [Pipeline design](pipelines.md) | Compare configuration, hooks and inheritance. Walk 7 OLX targets and Afisha sections. |
| [SQL probe](pipeline-probe.sql) | Reproduce checkpoint loss and missing follow-up work. Test the proposed keys. |
| [Consumers and release](consumers-and-release.md) | Trace tenant controls, live delivery, backfill, selectors, the TypeScript console and CI. |
| [v0.4 scope proposal](v0.4-scope.md) | Decide what ships, what requires more evidence and what moves to another review. |

The [December code-health review](../code-health-analysis-2026-12/code-health-analysis-2026-12.md)
records earlier findings. Its proposed ECA store and old project counts predate the move into SCFD.
This review used the local commit for the graph, source and tests. Code links pin corresponding lines
at `244e5e791c78fb78f0a774a54d94083620cddd45` in the remote-tracking history. New local-only code
is identified by project, symbol and commit. Concurrent changes to startup and eligibility are
excluded from the baseline. No running instance or release is represented by this snapshot.

## 1. How the system fits together

SCFD is a .NET module with a durable PostgreSQL engine, an HTTP host and clients, optional workers
and a shared web console. Embedded installations call Module. Self-hosted and provided deployments
use the Client against the HTTP surface. The source-enabled API composes both the source packages
and the private service layers. The separate real-estate search host shares Hosting.

```mermaid
flowchart TD
    Registry["OMD and ECA declarations"] --> Sync["SCFD package sync"]
    Files["Files"] --> Sync
    Sync --> Store["Publishers, sources, categories, settings"]
    Store --> Plan["Pipeline and target selection"]
    Setup["Profiles, operator API and startup seeds"] --> Plan
    Plan --> Runs["Scheduler and manual runs"]
    Runs --> Work["Frozen run, work items and leases"]
    Work --> Reader["Adapter, step broker and Collection fetcher"]
    Reader --> Discovery["Discoveries and page progress"]
    Discovery --> Work
    Reader --> Posts["Captures, links, revisions and posts"]
    Posts --> AI["Tagging, extraction and subjects"]
    Posts --> Media["Media queue and Files"]
    Posts --> Search["Search and read models"]
    Posts --> Events["Subscription events"]
    AI --> Events
    Events --> Pull["Consumer pull and cursors"]
    Web["Operator console and API clients"] --> API["Hosting and HTTP"]
    API --> Plan
    API --> Search
    API --> Pull
```

The arrows trace data and control. They do not imply one transaction. The current plan combines
scope URLs, adapter sections and profile choices. The proposed shared target makes this selection
explicit before the job runs.

### Who owns which decisions

| Boundary | Actual behavior at the baseline | Design consequence |
|---|---|---|
| Organization and source declarations | [OLX][olx] publishes organization, brand, publisher, source and a category binding. [Afisha][afisha] supplies the same identity chain with no category enum. | OMD holds organization and brand data. ECA remains portable. SCFD owns store identities. |
| Registration and storage | [The source host][host] composes both packages. [Hosting][boot] handles migration. [Startup][sync] then calls sync, catalog reconciliation, section registration and stage seeding. | Check the sync result before any follow-up. Keep package presence local to each host. |
| Collection plan | [Passive registration][passive], [profile setup][market] and the [registration broker][access] can all create or shape work. | Move plan ownership to registry declarations. Consumer choices must not select the limits of a shared crawl. |
| Execution | [The worker][monitor] queues schedules. [The planner][frozen] freezes configuration. [Claims][claim] use transactional locks. [Execution][step] resolves a broker by adapter and step. | Centralize scheduling, leases, retries, limits and idempotency. Keep provider behavior narrow. |
| Network and parsing | [The web broker][web] binds a reader to shared operations. The fetch layer handles [robots][robots], host pacing, redirects and [cooldowns][pause]. | Keep the same protections on new paths. A block or an omitted page is never evidence that a post disappeared. |
| Evidence and canonical posts | [Capture saving][post] finds a source-local key and checks [duplicates][dedup]. New and changed posts append [delivery events][events]. [Retention][scrub] can scrub expired bodies independently. | Source identity, discovery membership, a post revision and an event are separate identities. Preserve the source link and provenance. |
| Processing | The pipeline can [process saved readings][process]. Separate workers claim [tagging][tag] and [extraction][extract] jobs with budget checks. [Subjects][subjects] resolve posted evidence. [Reprocessing][eval] has its own evaluation path. | A paused crawl should not silently revoke processing of retained evidence. Keep policy, budgets and explicit reruns independent. |
| Assets | The service's [asset worker][asset] and [media store][media] handle queued assets. Publisher logos use Files during package sync. | Distinguish a new external download from serving an asset already stored. Apply current host and network controls to downloads. |
| Delivery and reads | Channel candidates can depend on the [producing pipeline][membership]. Selectors, backfill and [search][search] use different scope checks. | A target merge can change who gets a post even when every capture is correct. Compare selected IDs and cursor replay first. |
| Service and clients | Hosted HTTP, Module, Client, test fakes and the TypeScript library expose overlapping surfaces. The UI package supplies the administrative components. | Test the broker contract, operator authorization and actual JSON independently. See [consumer checks](consumers-and-release.md). |

## 2. What to resolve before changing the engine

### Source state and settings

The current [source response][read] is also part of the [frozen run][model] passed into
[execution][overlay]. It combines source identity, configuration, catalog state and availability.
Review the 5 unconfirmed types together with `ContentSourceSettingsEntity`. Avoid coupling the next
HTTP field rename to a change in historical run deserialization.

| Question | Proposed authority | Concrete case |
|---|---|---|
| Does the declaration exist in storage? | Stored publisher, source and category rows | Keep historical IDs across package absence. |
| May this host collect it? | The committed package set plus a valid stage binding | An Afisha-only host skips queued OLX work and expired OLX leases. |
| Did the operator pause it? | Pipeline state | Block new starts and new leases for that pipeline. Preserve the existing work for resume. Cancellation remains explicit. |
| Is automatic work due? | Stage schedule and operational cooldown | A manual-only stage can remain runnable. [Failure auto-off][release] currently disables schedules and records [the reason][levels]. |
| Can it fetch now? | Collection health, host budget and pacing | A temporary block must not hide stored posts. Shared host limits apply across targets. |
| May saved content be processed? | Stored processing policy, provenance, demand and budget | Keep the [strictest applicable mode][mode] across title and text sources. A collection pause cannot grant model access. |

**Agreed direction.** Pausing all collection pipelines leaves stored posts searchable, deliverable
and eligible for processing under existing policies. Package absence likewise prevents collection on
that host without changing shared rows. Distinguish this from disabling a processing stage itself.

**Transition risk.** The old catalog switch participates in [search][search], [tagging][mode],
[delivery][delivery] and [asset fetching][media]. Today an [automatic off record][catalogdef]
can carry `updated_by = unregistered`. An [unchanged write][catalog] keeps its old stamp. That field
alone cannot prove the operator's latest intent. Preserve existing switches through the sync work.
Before removing them, inventory affected entries and explicitly resolve ambiguous cases. Never silently
restore collection or broaden historical access.

### Storage, recovery and startup

- Local `55c1fdc5` includes the 3 range repositories. In that snapshot, `ContentPackageSyncService.SyncAsync`
  still applies individual plans and counts retirements. `ContentSourceCategorySyncService.ApplyAsync`
  still calls create and update separately. The approved [range spec](../../planning/version-track/v0.4/upsert-range.md)
  defines the replacement. Treat work in another checkout or an uncommitted file as pending verification.
- Files calls occur before the database transaction. A returned failure must stop the coordinator and
  startup. Read back unchanged parents, retain operator settings and publish eligible IDs only after
  commit. [Deferred route uniqueness][defer] makes a returned row provisional until commit.
- [Work completion][capture] calls the post broker, which opens [another transaction][post] and
  can commit a post and its event before the [work transaction][finish] commits. Test failure after
  the first commit. Replay must preserve the post revision, event identity and progress. This failure window follows from the code. Production was outside the review.
- [Link checks][danger] currently limit candidates before [scope validation][scopecheck].
  A restricted target can see no eligible work even with eligible links later in the queue.
  Include this case when changing selection. A target limit belongs after filtering.

## 3. Evidence and remaining decisions

The following evidence is reproducible at `55c1fdc5`. Tests ran in an isolated source archive
using the local package cache, .NET 11, Debug and a single MSBuild worker.

| Evidence | Result | Limit |
|---|---|---|
| `Scfd.Collection.Tests.Unit` filtered to `Pipelines` and `Olx` | 107 passed, 0 skipped | Covers the existing standalone runner, collection contracts and OLX. |
| `ScfdAdapters.Tests.Unit` filtered to `Sources.Afisha` and `Sources.Olx` | 134 passed, 0 skipped | Covers adapters and reader fixtures. The initial adapter build exited nonzero. The captured output omitted the cause. A clean rerun passed. |
| [SQL probe](pipeline-probe.sql) on PostgreSQL 19.0 | 10 assertions passed in a disposable container | Models current predicates and proposed target membership with synthetic rows. |
| [Project graph](project-map.md) and [consumer review](consumers-and-release.md) | Static analysis of both frontend members and all solution projects | No claim of NuGet release, live source access, complete CI, UI approval or deployment. |

Run the focused tests from `engineering/codebase/scfd.backend-services` in a checkout with restored packages.
The SQL command takes the relative path to this research folder. Use a disposable PostgreSQL 19 database.

```sh
dotnet test tests/Scfd.Collection.Tests.Unit/Scfd.Collection.Tests.Unit.csproj --filter 'FullyQualifiedName~Scfd.Collection.Tests.Unit.Pipelines|FullyQualifiedName~Scfd.Collection.Tests.Unit.Olx'
dotnet test tests/ScfdAdapters.Tests.Unit/ScfdAdapters.Tests.Unit.csproj --filter 'FullyQualifiedName~ScfdAdapters.Tests.Unit.Sources.Afisha|FullyQualifiedName~ScfdAdapters.Tests.Unit.Sources.Olx'
psql -X -v ON_ERROR_STOP=1 -f ../../research/architecture-analysis-2026-12/pipeline-probe.sql
```

**OQ-1.** Adopt typed registry declarations and bounded reader operations with a single SCFD engine?
Recommended. Use the [pipeline examples](pipelines.md) to confirm the boundary.

**OQ-2.** How far should v0.4 go? Recommend the [two-source proof](v0.4-scope.md) before a physical
pipeline merge. Keep deployment and package publication as separate decisions.

**OQ-3.** Which targets should be initially enabled, and who chooses the ceiling on each shared
target? Recommend explicit SCFD defaults subject to operator limits. Keep a new target unscheduled
until intentionally enabled. Preserve existing settings on upgrade.

[olx]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Olx/Declarations/OlxContentPackage.cs#L51
[afisha]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Afisha/Declarations/AfishaContentPackage.cs#L48
[host]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L29
[boot]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.cs#L65
[sync]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L48
[passive]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Registration/ContentSourceSectionRegistration.cs#L75
[market]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L111
[access]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Abstractions/Registration/IRegistrationBroker.cs#L80
[monitor]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/ScfdWorker.cs#L38
[frozen]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L124
[claim]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkClaimer.cs#L85
[step]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkExecutor.cs#L56
[web]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Readers/ScfdWebBrokerServiceCollectionExtensions.cs#L27
[robots]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L88
[pause]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L131
[post]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L51
[dedup]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L69
[events]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L117
[scrub]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Posts/CaptureScrub.cs#L21
[process]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresProcessingRepository.cs#L25
[tag]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Tagging/PostTagsBroker.cs#L120
[extract]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/PostExtraction/PostExtractionBroker.cs#L132
[subjects]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Subjects/SubjectBroker.cs#L246
[eval]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Reprocessing/PostReprocessingBroker.cs#L102
[asset]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Media/BackgroundServices/ContentSourceAssetWorker.cs#L19
[media]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L22
[membership]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryEventWriter.cs#L33
[search]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Search/PostgresPostSearchRepository.cs#L28
[read]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/ContentSourcesController.cs#L26
[model]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/FrozenRun.cs#L8
[overlay]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkExecutor.cs#L44
[release]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PipelineAutoOff.cs#L108
[levels]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PipelineAutoOff.cs#L122
[mode]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Tagging/PostgresPostTagsRepository.cs#L45
[delivery]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryEventWriter.cs#L144
[catalogdef]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Catalog/PostgresContentSourceCatalogRepository.cs#L103
[catalog]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Catalog/PostgresContentSourceCatalogRepository.cs#L70
[defer]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Migrations/091-category-route-transfers/Apply.sql#L16
[capture]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkCompletion.cs#L77
[finish]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkCompletion.cs#L284
[danger]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L183
[scopecheck]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L194
