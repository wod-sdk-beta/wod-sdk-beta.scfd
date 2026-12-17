# Pipeline contracts and registry extensions

[Architecture review](architecture-analysis-2026-12.md) · 2026-12-17 · Proposal for discussion

**Use one SCFD execution engine. Let a registry declare typed targets in C# and supply only the
source-specific behavior that turns those targets into observations.** Put the result of configuring
a package into an inspectable plan. Keep executable code in the package.

The review uses `55c1fdc5`. Links pin the cited code at `244e5e79`. The names in the design examples
are illustrative. The [SQL examples](pipeline-probe.sql) use temporary tables.

## 1. Choose where variation belongs

| Design | What a package author does | What happens when a source differs | Decision |
|---|---|---|---|
| Declarative rules for every step | Describes paths, pagination, conditions, branching and transformations as data | Afisha's dated links and a provider's opaque continuation need new operators, validation and versioning | Use data for choices SCFD can understand and validate. Avoid a language for writing readers. |
| Abstract pipeline with imperative implementations | Subclasses a pipeline and overrides the walk, failure handling or save order | The engine needs to constrain every override to preserve leases, replay, pacing and delivery | Keep inheritance inside a family of readers when it removes real duplication. Keep orchestration in SCFD. |
| **Typed declarations with small interfaces** | Supplies targets, defaults and a reader or broker. Special cases implement one operation. | A new page format changes one package. A genuinely new kind of durable work requires engine review. | **Recommend.** Test the package with fixtures and the engine with a fake. |

A C# factory can use loops, helpers and ordinary conditionals to construct 7 declarations. Its output
is still data. Building the same package with the same configuration must give the same normalized plan.
Do no I/O during declaration. A parser, an API continuation decoder or a routing strategy runs at execution
time. Do not serialize delegates, DI containers, credentials or arbitrary expressions into a plan.

### Existing pieces to reuse

- [OLX][olxHost] and [Afisha][afishaHost] already compose different readers over [the same 3 web
  operations][web]. [GenericStepBroker][generic] drives the fetch. [Stage selection][select] limits
  preview to enumeration and follow-up to detail. Keep that division of work.
- [Collection's typed broker][brokers] already translates a request into one page or a detail.
  The [standalone runner][walk] also walks pages and calls a handler. Its default [in-memory checkpoint][memory]
  fingerprints items. Keep that option for standalone consumers. Embedding its loop inside a leased SCFD
  step would give retries, progress and stop conditions 2 owners.
- [Adapter selection][adapter] and [step selection][step] currently use the last matching registration.
  Require one explicit binding per source and operation. Allow a generic web binding only when deliberately
  selected. Reject conflicts in both registration orders. Existing adapter keys can differ from source keys.
- [Instagram][insta] already supplies its own limits, validation and [step broker][custom]. Use its
  continuation fixtures to challenge the design. Enabling the provider is outside this trial.

### Proposed boundary

| Owner | Owns | Constraint |
|---|---|---|
| ECA and OMD | Publisher, source, category and organization declarations | Stay independent of SCFD scheduling and storage. |
| Registry or its SCFD adapter | Stable local target keys, typed selection, explicit supported operations, default limits and cadence | Keep tenant picks and database IDs out. Use the adapter for engine-specific configuration. |
| Collection | Request types, route resolution, provider parsing, pagination, normalized observations and failure evidence | A call performs one bounded page or detail operation. It returns a continuation. |
| SCFD Module | Composition, approval of limits, operator state, schedules, run snapshots, leases, retry, budgets, progress and persistence | Only the engine advances durable state. Central services enforce origin, robots, pacing and blocking rules. |
| Consumer | Which targets, filters, schema and subscription cursor it needs | A consumer cannot redefine the shared crawl by running setup. |

Start with the existing interfaces. Author a target in the SCFD-facing adapter where it can refer to
both the typed request and the stage. Keep the portable OLX library independent of engine contracts.
A second adapter may justify a reusable declaration helper. The [project graph](project-map.md)
shows the existing dependency directions.

## 2. Test the contract on 2 current registries

A target identifies a selection on a source, independently of the stage reading it. An external
category can be part of that selection. A city, account, locale or section can distinguish targets.

| Stable adapter key for the target | External member on OLX | Region | Current profile references |
|---|---|---|---|
| `apartments-rent` | `RealEstateApartmentsLongTermRent` | `tashkent` | Haven and Listings |
| `houses-rent` | `RealEstateHousesLongTermRent` | `tashkent` | Haven and Listings |
| `daily-rent` | `RealEstateDailyRent` | `tashkent` | Haven and Listings |
| `apartments-sale` | `RealEstateApartmentsSale` | `tashkent` | Listings |
| `houses-sale` | `RealEstateHousesSale` | `tashkent` | Listings |
| `commercial-rent` | `RealEstateCommercialPremisesRent` | `tashkent` | Listings |
| `commercial-sale` | `RealEstateCommercialPremisesSale` | `tashkent` | Listings |

**OLX.** Compared all [7 section URLs][olxAdapter] to the 917 external route literals by composing
the origin, the exact category route, `tashkent/` and the [newest-first query][olxOrder]. Each matched
one member. This checks the declared URLs. The site's current responses remain unverified. [OLX][olxRoutes] also
accepts a typed internal selection that can expand to multiple routes. Preserve the requested selector
and freeze the resolved route list separately.

**Afisha.** The [package][afisha] has no category binding. Its adapter exposes
[3 sections][afishaSection] for the Russian locale. [Ocharo][channels] takes fashion and exhibitions
as reader channels. Its [calendar][calendar] remains planned. Do not enable concerts just because
the reader supports them. The [reader can follow dated articles][afishaAdapter] outside a section's
path. Keep the origin policy central. Let the source recognize valid article URLs within it.

These example declarations use package constants before database IDs are available.

```text
source       olx_uz_website
target       apartments-rent
selection    external RealEstateApartmentsLongTermRent, region tashkent
stages       PostPreviewCapture, PostFollowUpCapture

source       afisha_website
target       fashion
selection    section fashion, locale ru
stages       PostPreviewCapture, PostFollowUpCapture
```

The package can use the current OLX request type directly. This sketch shows the proposed adapter
boundary. `PreviewTarget` is illustrative. The source-specific request already exists.

```csharp
var rent = new PreviewTarget<OlxGetAllRequest>(
    key: "apartments-rent",
    request: new OlxGetAllRequest
    {
        ExternalCategory = OlxExternalCategoryType.RealEstateApartmentsLongTermRent,
        Region = "tashkent"
    });
```

At registration, close a generic adapter over `TRequest` and its broker. Key that binding by the source
and operation. At runtime the worker sees a common job containing IDs, a version, a normalized selector
and a continuation. When a page result preserves every required observation, the binding reconstructs a
typed request and calls `GetAllAsync` once per page. Persist the stable category key, never a CLR type
name or enum ordinal. Validate and version the conversion both ways.
An Afisha binding can construct a URL from the section and locale and use the same result contract.

A registry can resolve both through the same operation contract. Afisha needs no synthetic external
category. Treat a supported section, a configured collection target and a consumer's selection as
3 different facts. Define a target once and reference it from the stages that use it.

## 3. Keep the extension surface small

| Decision | Default | Extend when |
|---|---|---|
| Select and validate input | Use a registered source key and one typed selection. Validate field combinations in package tests. | A source needs a region slug, section, account or typed provider filter. |
| Resolve routes | Return one or more bounded routes with stable references. Validate each resolved destination centrally. | A typed category expands or a provider uses an opaque continuation. |
| Read one operation | Reuse the Collection broker when its result preserves the required observations. Keep cancellation, usage, outcomes and retry hints. | A source needs richer observations, a different transport or response interpretation. |
| Normalize identity | Return the source-local external item key with its URL. | A registry canonicalizes locale variants or provider IDs. |
| Constrain work | Engine applies host ceilings. A provider may narrow a limit or require a longer delay. | A finite API page size or provider quota requires stricter rules. |

Do not add general `BeforeRun`, `AfterSave` or `OnFailure` callbacks. If a second real source needs a
different operation, specify its inputs, outputs, side effects and conformance cases before adding a seam.

**One important gap.** The current [page result][spage] contains the requested URL, discovered items,
a continuation, completion and resource usage. The [cursor][cursors] embeds a route ordinal and URL.
Neither field is a durable category-row reference. Resolve category identity once before fetching,
supply the correlated route to the step, and record each attempted route and outcome, even for empty
pages and failures. Store observed redirect destinations when available. Never infer historical identity
from a present-day URL prefix. A page can produce several discoveries even when the target is a parent.

**Preserve observations.** [`GenericStepBroker`][rich] returns all captures, link observations and multiple
next steps. The default Collection [`GetAllAsync`][projected] reduces inline captures to discovered URL
summaries. [`NextPage`][nextpage] selects the first valid listing URL different from the current page.
[`GetByIdAsync`][single] selects 1 capture, preferring the primary one. Before replacing a binding, compare
both paths on a fixture with 2 listing continuations, an inline capture and several detail captures.
Keep a reader or step broker for sources that require the richer result.

## 4. Target identity comes before merging pipelines

Retain the agreed logical identity of one pipeline per source and stage, with multiple targets.
**Share target identity across stages.** Giving each stage its own unrelated target would sever the
connection from a preview to a detail. Leave current physical pipeline IDs in place until these
relationships survive replay.

| Concept | Proposed identity | What can change |
|---|---|---|
| Pipeline definition | Source key + stage | Cadence, limits, selected targets and handler version |
| Target | Source key + stable target key | Name and ordinary configuration. A different business selection gets a new key. |
| Stage binding | Pipeline ID + target ID | Membership, limits and explicit overrides |
| Run | One immutable run ID per invocation of a stage | Freeze plan revision, handler version, effective policy and selected target revisions. |
| Target execution | Run ID + target ID | Independent counts, attempt state, failure and stop reason |
| Progress | Stage binding + selection revision + route identity | Page or cursor advances only after durable acceptance. |
| Discovery | Source ID + external item key | Many targets may observe one item. Keep the memberships and observation history. |

A route change can preserve a target's intent. Invalidate only the affected route cursor. Store the
resolved route value and category row ID in the run history because a route may later transfer to another
member. For an internal selection store the requested internal key and each resolved external row.
For an external selection retain the requested row, including a retired predecessor. A section can carry a
section key and no category. Preserve links to earlier plans when definitions change.

### What breaks with a direct row merge

| Current rule in the store or engine | Consequence | Required proof |
|---|---|---|
| The [unique key][identity] uses source and scope. [Migration 090][rename] renamed the source column. | Two whole-source stages collide. | Distinguish stage identity. Preserve existing references during the transition. |
| [SeedCatalogAsync][up] clears other entry URLs for a pipeline. [Page identity][page] carries a page key. | Target B can discard A's unfinished pages. | Restart B while A has an unfinished cursor. A resumes exactly where it stopped. |
| [Listing identity][listing] spans the source. [Membership][association] is unique by pipeline and discovery, with one catalog URL. | A second matching target overwrites the first association. | Retain both associations and deduplicate the item independently. |
| [Due checks][due] and [detail claims][follow] require the discovery's pipeline ID. [Processing][process] also consults origin, URL and scope. | A separate follow-up pipeline may see zero eligible discoveries. Broadening it to the source may admit unrelated items. | Join through shared target membership before limiting work. Test one item in A and B and a second only in C. |
| [Active run reuse][run] keys on pipeline and kind. [Work insertion][work] deduplicates run, step and target URL. | A second request can return an unrelated active run. Identical URLs can lose attribution. | Coalesce only a compatible target set and revision. Preserve all proven memberships when sharing one fetch. |
| [Setup][market] resolves by source and URL and supplies [limits on creation][limits]. | The first setup can pick [60 items][haven] or [500 items][listings] for shared rental searches. | Reverse setup order. The normalized plan and all consumer selections stay identical. |

In the [PostgreSQL 19 probe](pipeline-probe.sql), cases 1–6 reproduce the current key and query
behavior with synthetic relations. Cases 7–10 check the proposed relationships. Starting B left 0
pending A pages. A second observation left 1 association. The separate follow-up ID found 0 items,
while the original ID found 1. With the proposed keys, A kept its page, both memberships survived,
follow-up selected the item once and C stayed excluded. These examples isolate predicates.
They do not exercise production migrations, row locks, worker concurrency or end-to-end delivery.

### Run behavior to specify

1. Resolve a single validated registry snapshot. Normalize target keys, reject duplicates and missing
   providers, and validate declared capabilities before scheduling. Bind only sources accepted by the
   host. Fail an invalid plan before publishing any new runnable state.
2. Freeze the requested target set, resolved route manifest and handler version. Preserve an old
   handler while its queued work can run, or record an explicit incompatibility and require re-planning.
   A different installed implementation must never silently resume an incompatible cursor.
3. Enforce per-target limits under a shared run ceiling. Give each due target a chance before spending
   the balance. A bad target can fail independently. Shared host cooldown, cancellation and source-wide
   safety rules still affect every applicable target. Prevent implicit overrides of shared ceilings.
4. Claim detail work through the union of selected targets. Use a durable reservation per source item
   and revision. Record all matching targets, including those whose duplicate fetch was avoided.
   Distinguish a completed page with no matches from a failed page.
5. Persist observations and progress together where possible. Where capture writes commit separately,
   require idempotent replay and test a crash between the 2 commits. Never move a cursor beyond a
   failed write. Aggregate target failures into a partial run with per-target diagnostics.
6. Recheck current host eligibility, pause, cancellation and safety at dispatch and claim. Freeze
   reproducible configuration. Never use stale run settings as permission to ignore a later stop.

### Cutover criteria

- Match old and new plans from fixtures. Test reversed registration and setup order, unknown keys,
  duplicate bindings, a single missing package and empty hosts. No fixture makes a live request.
- Compare the set of observations, links, continuation, resource usage, failures, cancellation, redirects
  and timing hints. [Collection's existing page shape][spage] alone cannot promise parity with
  [the engine's step][generic]. Keep check and detail behavior under explicit tests.
- Prove recovery after a worker dies, a lease expires, a definition changes and one target fails.
  Test the next target's progress and a user's manual run during an active schedule.
- Compare channel, backfill and selector results for the same target fixtures. Retain subscription IDs,
  cursors and history. See [consumer migration](consumers-and-release.md). Keep old boundaries when
  historical membership cannot be proven.
- One execution owner per selection. Compare plans and replay saved fixtures offline. Never run both
  implementations against a live source to compare them.

[olxHost]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceServiceCollectionExtensions.cs#L25
[afishaHost]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoServiceCollectionExtensions.cs#L19
[web]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Readers/ScfdWebBrokerServiceCollectionExtensions.cs#L27
[generic]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Readers/GenericStepBroker.cs#L57
[rich]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Readers/GenericStepBroker.cs#L193
[projected]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection/Collection/SourceCollectionBroker.cs#L63
[nextpage]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection/Collection/SourceCollectionBroker.cs#L178
[single]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection/Collection/SourceCollectionBroker.cs#L99
[select]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L226
[brokers]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection.Abstractions/Collection/ISourceCollectionBroker.cs#L33
[walk]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection/Pipelines/SourceCollectionPipelines.cs#L86
[memory]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection/Pipelines/InMemorySourceCollectionCheckpointRepository.cs#L10
[adapter]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L65
[step]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkExecutor.cs#L56
[insta]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Instagram/InstagramSourceAdapter.cs#L14
[custom]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Instagram/InstagramStepBroker.cs#L13
[olxAdapter]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/OlxAdapter/OlxSourceAdapter.cs#L49
[olxOrder]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Olx/OlxSourceCollectionBroker.cs#L72
[olxRoutes]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Olx/OlxSourceCollectionBroker.cs#L60
[afisha]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Afisha/Declarations/AfishaContentPackage.cs#L48
[afishaSection]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Afisha/AfishaUrls.cs#L12
[channels]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/ocharo-event-sources.json#L313
[calendar]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/ocharo-event-sources.json#L332
[afishaAdapter]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Afisha/AfishaSourceAdapter.cs#L38
[spage]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection.Abstractions/Collection/SourceCollectionPage.cs#L12
[cursors]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Collection/Collection/SourceCollectionBroker.cs#L195
[identity]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql#L153
[rename]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L42
[up]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresDiscoveryRepository.cs#L49
[page]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Migrations/008-pipeline-stages/Apply.sql#L69
[listing]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresDiscoveryRepository.cs#L150
[association]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresDiscoveryRepository.cs#L166
[due]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresDiscoveryRepository.cs#L218
[follow]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresDiscoveryRepository.cs#L185
[process]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresProcessingRepository.cs#L25
[run]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L58
[work]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L324
[market]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L111
[limits]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L126
[haven]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProfile.cs#L41
[listings]: https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/244e5e791c78fb78f0a774a54d94083620cddd45/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProfiles.cs#L55
