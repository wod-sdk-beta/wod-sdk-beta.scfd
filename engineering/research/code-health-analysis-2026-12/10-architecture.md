# 10 architecture -- package graph, extraction boundaries, forms, Core, domain model, risks and target shape

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

Re-checked at `0401a774`. Core at `v11.0.45-beta`. Nothing built, restored or run; every claim below is from
csproj files, source and docs. Cited, not repeated: the repository-layer reviews
[A](repository-layer-a-aggregates.md), [B](repository-layer-b-write-safety.md),
[C](repository-layer-c-routes.md) and [D](repository-layer-d-tests-core.md), and the area files
`02-*` to `05-*`, which existed when the findings were written. `01`, `06`, `08` and `09` landed afterwards:
their headings and overlapping entries were read, the rest was not, and no area 07 file existed yet.

Overlap with those four files (the lead doc merges each row into one entry):

| Here | Sibling | Note |
|---|---|---|
| 10-1 | 06-13, 01-18 | 06-13 folds `Scfd.RealEstate.Api` into `Scfd.Api`; 10-1 adds that Module must implement the search contract either way |
| 10-2, 10-6 (service layers) | 06-11 | Opposite directions: 06-11 moves report SQL into `Scfd.Application`/`Scfd.Persistence`, 10-2 and 10-6 move media into a Module lane and shrink those layers. Decide once |
| 10-6 (Abstractions, `packages/Domain`) | 01-18, 01-24 | Same split of the contract; 01-18 lists the four surfaces |
| 10-12 | 01-20 | Same interface, different members |
| 10-14, 10-M4 | 01-19, 08-7, 08-12, 08-13, 08-T1 | Route and model mirror; 10-M4 and 08-T1 are the same test |
| 10-P1, 10-15 (enum converters) | 01-22 | 01-22 has the wire casings; 10-P1 is the three algorithms behind them |
| 10-16, 10-17, 10-19, 10-DD10 | 09-18, 09-19, 09-D1 | Vocabulary and the source state model |
| 10-DD1, 10-DD7, 10-DD8 | 09-12, 09-13, 09-D3 | Package inventory docs; 09-D3's single list is the fix for all |
| 10-DD2 | 09-18, 09-23 | `real-world-model.md` |
| 10-DD3 | 01-9, 01-10, 09-15, 09-D1 | `contract.md` against the 2026-12-14 rule |
| 10-M7 (via 04-2) | 09-1 | The CI tier list |
| 10-7 (via 04-D2) | 09-P1 | Packability of the release line |

Measured base (script over the 84 csproj files, `bin/` and `obj/` excluded):

| Group | Projects | Code |
|---|---|---|
| `packages/` (SCFD family) | 6 | Module 335 files / 28,144 lines · Abstractions 234 / 8,596 (311 public types) · Testing 26 / 7,110 · Hosting 37 / 2,265 · Client 22 / 840 · Domain 8 / 170 |
| `sources/` | 24 | Collection 41 / 2,859 · Collection.Abstractions 49 / 1,098 · Olx 14 / 6,290 · 17 readers 238-1,763 each · Module 39 / 2,748 · Integrations 25 / 1,136 |
| `delivery/` | 1 | 1 file / 17 lines |
| `service/` | 6 | Scfd.Api 40 / 4,832 · Infrastructure 11 / 582 · Persistence 2 / 194 · Application 7 / 80 · Domain 2 / 8 · RealEstate.Api 5 / 249 |
| `to-extract/` packages | 23, for 7 targets | about 6,200 lines: be 2,346 · eca 2,160 · countries 1,029 · platforms 327 · omd 133 · social media 127 in 9 projects · ore 72 · posts 6 |
| tests | 22 | 12 under `tests/`, 10 under `to-extract/*/tests` |

## Summary

- Verdict: the engine works and its satellites are carefully guarded, but the structure is inverted. The 2,160-line ECA family has
  10 MSBuild guards and 16 architecture facts; the 28,144-line Module and the 311-type contract have no layer rule at all.
- Top risk 1 (10-9): two source models run side by side. The one being matured (ECA categories, collection brokers, collection
  pipelines) has no production reader or caller; the engine still runs on adapter sections, pipeline scopes and provisioners.
- Top risk 2 (10-3, 10-13): the contract is not the boundary. Hosting uses 64 Module-internal types through `InternalsVisibleTo`,
  and the three forms have no consumer: Events reads SCFD over raw HTTP, not through `Scfd.Client`.
- Top risk 3 (10-7, 04-D2): 7 extraction targets for about 6,200 lines, three of them with no consumer, and a release line on
  which only 2 of 11 packable packages (187 lines) can ship until all of them are extracted.
- Vocabulary (10-16, 10-17): one thing has up to five names (section, pipeline, scope, category, catalog entry) and one name up
  to four things (`Sources`, `Catalog`, `Registry`, `Pipeline`); the glossary covers the three stage names only.

## Confirmed defects

### 10-1 (medium) One contract across forms is broken: listing search exists only in the Client

- Status: open at HEAD `0401a774`.
- layer: `packages/Abstractions`, `packages/Module`, `packages/Client`
- where: [`IRealEstateSearchBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Reads/IRealEstateSearchBroker.cs#L7) is implemented only by
  [`ApiRealEstateSearchBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Reads/ApiRealEstateSearchBroker.cs#L9) (registered at [`ScfdClientServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/ScfdClientServiceCollectionExtensions.cs#L45)).
  Module holds the capability (`B/packages/Module/Search/PostgresPostSearchRepository.RealEstate.cs`) behind the internal
  [`IPostSearchService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Search/IPostSearchService.cs#L8) and the internal mediator queries in `B/packages/Module/ApiOperations/Search/Queries/`.
- rule: wod-ws `conventions/development/capability-forms.md` § Contract -- "must keep one contract across every form; a consumer
  changes form by configuration, never by code".
- reproduction: a product registered with `AddScfdClient(…)` + `AddScfdRealEstateClient(…)` injects `IRealEstateSearchBroker`.
  Replace both calls with `AddScfd()`; the first resolve throws `InvalidOperationException` (no service registered), and no public
  Module type can stand in. Not run (read-only review): it follows from the interface having one implementer and one
  registration in all of `B/`. No conformance suite covers the interface; its one test is [`PostSearchEndpointTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L152).
- related: the two `Reads` brokers name members without `Async` (`SearchListings`, `GetAllContentSources`, `GetPostById`) while the
  other eight brokers use it.
- fix: one public `IPostSearchBroker` in the contract with `…Async` members, implemented by Module over `IPostSearchService` and by
  Client over HTTP, run by a conformance suite on both; delete `IRealEstateSearchBroker`.

### 10-2 (medium) The engine reads a table only the unpacked host writes, so media copies exist in one form only

- Status: open at HEAD `0401a774`; only `B/service/` writes `scfd.source_assets`.
- layer: `packages/Module` (schema, reads) against `service/Scfd.Persistence` and `service/Scfd.Infrastructure` (writes)
- where: `scfd.source_assets` and `scfd.source_image_policy` are created by Module's set (`B/packages/Module/Migrations/007-source-assets/Apply.sql`,
  `023-source-image-policy/Apply.sql`). Module reads the table at [`DeliveryMediaFiles.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryMediaFiles.cs#L36-L41) and
  [`PostgresContentSourceOverviewReadRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/PostgresContentSourceOverviewReadRepository.cs#L87) · [L110](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/PostgresContentSourceOverviewReadRepository.cs#L110) · [L150](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/PostgresContentSourceOverviewReadRepository.cs#L150) · [L473](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/PostgresContentSourceOverviewReadRepository.cs#L473). Its only writers are
  [`PostgresContentSourceAssetRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L30) · [L67](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L67) · [L110](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L110) · [L140](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L140), driven by the worker in
  `B/service/Scfd.Infrastructure/Media/BackgroundServices/`. Neither project is packed, and `packages/Hosting` does not hold them.
- rule: capability-forms § Layout -- "must build the service by hosting the Form 1 module, never by implementing the logic a
  second time"; domain-structure § Backend -- "must keep reusable capability contracts and persistence in their owning SDK packages".
  [`architecture.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L43-L46) calls the asset models "host-owned", yet the engine's delivery and overview queries join them.
- reproduction: Form 1 host (`AddScfd()` + `MigrateScfdOnStartupAsync()`), capture a post with images, `IDeliveryBroker.PullAsync`:
  every `media[].fileRef` the engine would fill stays null for good, because nothing in any package inserts a `source_assets` row
  (a capture may carry its own `PostMedia.FileRef`, kept by [`DeliveryMediaFiles.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryMediaFiles.cs#L102), but no reader under `B/sources/` sets one).
  The same pull against `Scfd.Api` returns file ids. `Scfd.RealEstate.Api` (Hosting only) behaves like Form 1. Not run (read-only
  review): the Integration tier proves the join only with a row its own SQL inserts
  ([`PullDeliveryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Delivery/PullDeliveryTests.cs#L166-L190) · [L220](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Delivery/PullDeliveryTests.cs#L220)), and no conformance fact asserts `fileRef`
  ([`ContentSourceOverviewBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Sources/ContentSourceOverviewBrokerConformance.cs#L336) seeds one and checks only the image URLs).
- fix: media copy becomes a Module lane (`packages/Module/Media/`: entity, repository, worker, policy) behind a contract port for
  the file store, composed by Hosting like the other lanes; `service/Scfd.{Domain,Application,Infrastructure,Persistence}` keep
  only what is truly the host's, or disappear (see 10-6).

## Plausible

### 10-P1 (medium) Three snake-case algorithms write the store, the wire and the verbs

- Status: unchanged at HEAD `0401a774`; the run still settles it.
- layer: core kernel first, then `packages/Module`, `packages/Abstractions`
- where: the store writes enum text through `B/packages/Module/Persistence/SnakeCaseEnum.cs` (22 files use it), which reads the
  staged kernel piece `EnumSnakeCaseNames<TEnum>` / `SnakeCaseNames.Of` (`B/to-extract/be/packages/Abstractions/Foundation/Naming/`).
  The wire uses `JsonNamingPolicy.SnakeCaseLower` ([`SnakeCaseEnumConverter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Serialization/SnakeCaseEnumConverter.cs#L7)). Host verbs
  print with core's `CaseMapper.ToSnakeCase` ([`PipelinesVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Pipelines/PipelinesVerb.cs#L597), [`Marketplace/MarketplaceSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Marketplace/MarketplaceSetupVerb.cs#L192),
  [`Ocharo/OcharoSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs#L211)). Core already ships `Foundation/Naming/{CaseMapper,EnumNameMapper}` in the same namespace the
  staged piece targets (`WoD.Sdk.Beta.Be.Foundation.Naming`).
- risk: the three differ on acronyms and digits by construction (`TVStand` is the staged piece's own example), so a new member
  such as `Html5Page` or `AIReview` may be stored under one text, sent under another and printed under a third.
- run to confirm: a unit test that walks every enum of every `WoD.Sdk.Beta.Be.Scfd*` assembly and asserts
  `SnakeCaseNames.Of(name) == CaseMapper.ToSnakeCase(name) == JsonNamingPolicy.SnakeCaseLower.ConvertName(name)`, plus the
  acronym and digit samples.
- fix: one algorithm in the kernel. Core moves `CaseMapper` and `EnumNameMapper` down into `WoD.Sdk.Beta.Be.Abstractions`; the
  staged `SnakeCaseNames` and `EnumSnakeCaseNames` are deleted; the wire converter and `SnakeCaseEnum` read the kernel mapper.

### 10-P2 (low) The contract fails to initialize on a host without time zone data

- layer: `packages/Abstractions`
- where: [`ContentSourcePostDates.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourcePostDates.cs#L10) --
  `internal static readonly TimeZoneInfo DefaultTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tashkent")`.
- risk: a static field of a public static class in the contract does a system lookup. Where tz data is absent (a trimmed
  container, `InvariantTimezone`), the first call to `ContentSourcePostDates.Timing` throws `TypeInitializationException` in
  Module, in the fake and in any product that reads the contract. It is also a market default inside the generic contract (10-11).
- run to confirm: call `ContentSourcePostDates.Timing(post, now)` in a `runtime-deps` Alpine container without `tzdata`.
- fix: no default zone in the contract; the caller passes the zone, taken from the pipeline's own `TimeZone`.

## Design improvements

### Package graph

#### 10-3 (high) Module's internals are the real host interface

- layer: `packages/Module`, `packages/Hosting`, `service/*`, `sources/Module`
- where: [`WoD.Sdk.Beta.Be.Scfd.Module.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/WoD.Sdk.Beta.Be.Scfd.Module.csproj#L48-L56) opens internals to five production assemblies
  (`ScfdAdapters.Module`, `Scfd.Hosting`, `Scfd.Api`, `Scfd.RealEstate.Api`, `Scfd.Infrastructure`) beside ten test tiers. Module
  has 120 public and 381 internal types. Hosting names 64 Module-internal types: every controller sends an internal mediator
  message ([`TenantsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/TenantsController.cs#L43), [`PipelinesController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L33)). The host's
  Infrastructure handles Module-internal commands ([`ProcessingRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Processing/Handlers/ProcessingRequestHandler.cs#L15)),
  and the provisioners declare sources through the internal [`IContentSourceDeclarations.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/IContentSourceDeclarations.cs#L7).
- effect: the contract's brokers are one of two entrances. A host built from the packed `Scfd.Module` and `Scfd.Hosting` by
  anyone else cannot add an operation the way `Scfd.Api` does; tenant and scope checks live only in the internal handlers
  (`B/packages/Module/ApiOperations/Delivery/Handlers/SubscriptionsRequestHandler.cs`), so they belong to the HTTP path, not to the contract.
- fix: `ApiOperations/` (87 files, 1,792 lines: messages, handlers, validators) moves into `packages/Hosting` as its application
  layer over the public brokers; what Hosting still needs becomes public contract (search, processing reruns, source declaration);
  Module keeps `InternalsVisibleTo` for test tiers only, and a guard refuses any other (10-M1).

#### 10-4 (medium) The Collection family's dependency on ECA is nominal

- layer: `sources/Collection.Abstractions`, `sources/Collection`, `sources/Collection.Testing`
- where: the three projects reference `Eca.Abstractions.ToExtract` (`B/sources/Collection.Abstractions/*.csproj:13`,
  `B/sources/Collection/*.csproj:16`, `B/sources/Collection.Testing/*.csproj:17`). No file of `Collection.Abstractions` names an ECA,
  OMD or Platforms type or namespace (50 public types checked). `Collection` uses only `WoD.Sdk.Beta.Be.Foundation.Enums`, the
  staged kernel pieces that arrive through ECA ([`SourceCollectionBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Collection/SourceCollectionBroker.cs#L2) · [L136-L143](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Collection/SourceCollectionBroker.cs#L136-L143)).
  `Collection.Testing` uses `ContentSourceKey` once, for a key-format assertion ([`SourceCollectionBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection.Testing/SourceCollectionBrokerConformance.cs#L44)).
- effect: the guard and the docs prescribe the reference ([`Directory.Build.targets`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L91-L100), [`sources-family.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/sources-family.md#L50) · [L94](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/sources-family.md#L94)), so
  the "Sources, Collection, Delivery" order rests on a transit for kernel pieces. Every Collection consumer inherits ECA, OMD,
  Platforms and Files.Abstractions, and the Collection contract cannot pack until ECA does (04-D2).
- fix: `Collection.Abstractions` references the kernel alone; `Collection` takes the enum pieces from the kernel once they land
  there; `Collection.Testing` checks the key with `KeyConstants.SnakeCasePattern`. Confirm with one build after deleting the three lines.

#### 10-5 (medium) Fetching is a second copy of a repository that already exists

- layer: `sources/Collection` (Fetching, Rendering), `sources/Integrations`, `sources/Collection.Abstractions` (Fetching, Challenges, Rendering)
- where: `wod-ws/workbench/wod-sdk-beta/wod-sdk-beta.ore` exists since 2026-12-03 (57 commits) with 13 packages --
  `Ore.Http.*`, `Ore.Pages.*`, `Ore.Challenges.*`, `Ore.Sessions.*`, `Ore.Solvers[.Abstractions]`, `Ore.Browser`, `Ore.Testing` -- and
  `wod-sdk-beta.browser` holds the renderer contract. SCFD pins neither ([`Directory.Packages.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Packages.props#L11-L14)) and keeps its own page
  fetcher, robots cache, host gate, challenge detectors, proxy and session leases and 2Captcha client: `Collection/Fetching` 16
  files / 1,640 lines, `Integrations` 25 / 1,136, plus 23 contract files.
- effect: the defects 05-1, 05-2 and 05-3 sit in code the backlog already plans to replace ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L384), "v0.4 or
  v0.5"), and that row still describes ORE as three packages.
- fix: SCFD pins `OreSdkVersion` and binds ORE's page broker; `Collection/Fetching`, `Collection/Rendering`, `Integrations` and the
  Fetching, Challenges and Rendering contract folders are deleted; `Scfd.Collection[.Abstractions]` keeps captures, readers and
  the collection brokers only. Fix 05-1..05-3 in ORE if they reproduce there, not here.

#### 10-6 (medium) Grain: seven units are below one choice, two are far above it

- layer: solution
- too fine (lego-grain § Floor, "a unit no consumer would take alone stays inside its owner"):
  - `B/delivery/Abstractions` -- one file, 17 lines (`PostQueryConstants`), one consumer (`Scfd.Abstractions`), a "family" of its own.
  - `B/to-extract/eca/packages/Domain` -- one enum, 17 lines; it exists to dodge the cycle in A-D5.
  - `B/packages/Domain` -- 8 files, 170 lines, one consumer: seven search enums and paging constants, while 62 other enum files
    sit in `packages/Abstractions`. The domain/contract split follows no rule.
  - `B/to-extract/eca/packages/SocialMedia/Abstractions` -- zero source files; six production projects reference it only to reach
    two constants classes (the per-network shells: 04-D11).
  - `B/service/Scfd.Domain` (2 files, 8 lines), `Scfd.Application` (7 / 80), `Scfd.Persistence` (2 / 194): three projects for the
    media feature of 10-2, while `Scfd.Api` itself holds 4,832 lines, two SQL repositories among them
    (`B/service/Scfd.Api/Pipelines/PostgresPipelineReportRepository.cs`, `Media/PostgresAssetsReportRepository.cs`).
  - 17 reader projects with one consumer each (`sources/Module`); Caex, Craftfair and Uzexpocentre are two files each.
- too coarse (lego-grain § Split):
  - `packages/Module` -- 20 lane folders, 28,144 lines, one assembly, one migration set; about 11,500 lines (Subjects,
    PostExtraction, Tagging, Search, Reprocessing, Budget) are post understanding, not collection or delivery.
  - `packages/Abstractions` -- three audiences in one package: the consumer contract (Delivery, Posts, Subjects, Reads), the reader
    author's seams (Steps, Extraction, 16 Collection types) and the console's read models (`Sources/`, 50 files).
- fix: fold the first five into their owners (PostQueryConstants into the delivery contract of 10-13, `ContentSourceReadMethod`
  into Platforms per A-D5, `packages/Domain` into the contract, the social constants into Platforms); split Module and the
  contract along the families of the target shape below.

#### 10-7 (medium) Seven targets, three without a consumer, one family cycle

- layer: `to-extract/`
- where: `Posts.Abstractions` (`IPost`, no member), `Countries.Abstractions` (1,029 lines, "parked", [`countries.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/countries/countries.md#L14)) and
  `Ore.Urls` have no project reference from anything but their own tests. `IPlatform`, `InstagramPlatform`, `PlatformType`,
  `ITaxonomy` and `ICountry` are named nowhere outside their own packages. A declaration's `Organizations` and `Brands`
  ([`ContentPackageDeclaration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentPackages/Models/ContentPackageDeclaration.cs#L13-L16)) are read by tests only: nothing
  stores or serves them. The chain is be, OMD, `Eca.Domain`, Platforms, ECA (A-D5 is the cycle), then Collection, then SCFD.
- rule: world-packages § Serving -- "must ship one registry contract per model that all three ways implement"; no `I…Registry`
  exists for any model. sdk-extraction § Decision moves a foreign piece out "as it is"; it does not ask for a contract ahead of
  its first member.
- effect: changing one declared source will cross up to five version lines for about 6,200 lines of code, and four of the
  eight planned repositories would open with one file each.
- fix: three targets, not seven. (1) `be`: the kernel and test-kit pieces, landed in core now. (2) One world target holding
  OMD and Platforms as two families (`WoD.Sdk.Beta.Be.Omd.*`, `…Platforms.*`), the read-method enum and the network constants
  inside Platforms; Countries joins it when a model references a country. (3) ECA. Delete `Posts.Abstractions`, `Ore.Urls`, the
  eight network projects and the empty aggregator; `Ore.Testing`'s `UrlChecks` goes into the existing `WoD.Sdk.Beta.Be.Ore.Testing`.

#### 10-8 (low) Tier and name boundaries leak

- layer: `tests/`, solution naming
- where: the engine's unit tier references the host and five readers ([`Scfd.Tests.Unit.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Unit/Scfd.Tests.Unit.csproj#L21-L26)), its
  integration tier two readers ([`Scfd.Tests.Integration.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Scfd.Tests.Integration.csproj#L27-L28)), its migrations tier the host's persistence
  ([`Scfd.Tests.Migrations.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Migrations/Scfd.Tests.Migrations.csproj#L27)). Reader projects carry four name forms: folder `sources/`, ids `ScfdAdapters.*`, the solution
  folder `/Packages/Registries/` ([`Scfd.BackendServices.slnx`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Scfd.BackendServices.slnx#L14)), the planned `Scfd.Sources.{Registry}`; the tiers add
  `ScfdAdapters.Tests.*` and `ScfdSources.Tests.E2E`.
- rule: domain-structure § Families -- "must use one name form per domain".
- fix: the reader conformance facts (`B/tests/Scfd.Tests.Unit/Steps/Deployed*ConformanceTests.cs`) move to the source tier; each
  source package is `Scfd.Sources.{Registry}` in `sources/{Registry}` with `Scfd.Sources.Tests.{Tier}`; `ScfdAdapters` and
  `Registries` disappear as names.

### Extraction boundaries

#### 10-9 (high) Two source models run in parallel, and the matured one is not wired

- layer: `to-extract/eca`, `sources/Collection`, `sources/Olx`, `packages/Module`, `sources/Module`
- where:
  - Category rows have no reader. `scfd.content_source_categories` is read only by the sync that writes it
    ([`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L34));
    `CategoriesOf<T>` ([`ContentSourceCategoryQueries.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ContentSourceCategoryQueries.cs#L13)) has no caller. The store behind them is
    the subject of A-D2, A-D12, B-C2, C-C2, C-C3, C-D1..D5 and migration 091.
  - Collection brokers have no caller. Nothing in `packages/`, `service/` or the readers names `ISourceCollectionBroker`, the
    static and rendered brokers, `SourceGetAllRequest`, or the family's own pipelines (`B/sources/Collection/Pipelines/`, 11 files,
    `ISourceCollectionPipelines`); `AddSourceCollection` is called for its `.Fetch` builder alone
    ([`ScfdFetchingServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Capabilities/ScfdFetchingServiceCollectionExtensions.cs#L23)). 05-9 shows the OLX case.
  - The engine runs on the other model: adapter sections ([`OlxSourceAdapter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/OlxAdapter/OlxSourceAdapter.cs#L47-L56), seven hard-coded
    catalog URLs beside 917 `[EnumRoute]` members in `B/sources/Olx/OlxExternalCategoryType.cs`), `PipelineScope`, `GenericStepBroker`
    and provisioners that declare 15 of the 17 sources at run time (C-C1, 05-10).
- effect: the v0.4 effort since 2026-12-09 hardens vectors production does not execute, while the path that serves Events and
  Haven keeps its older shape; "Refactor `GenericStepBroker` into a pipeline step over the collection broker" and "Setup resolves
  synced sources strictly by key" are still open (`engineering/planning/version-track/v0.4/v0.4.md` Iterations 14 and 22).
- fix: one model. A pipeline's scope is a set of category members of its source; a section is derived from a category, never
  declared beside it; the engine's Post Preview Capture step calls the source's collection broker; the Collection family's own
  pipelines and checkpoints are deleted (the engine's pipelines are the only ones); every source ships a content package and no
  provisioner declares. Until that lands, treat category storage and the collection brokers as unconfirmed, not as the base.

#### 10-10 (medium) ECA owns a concept but not an aggregate

- layer: `to-extract/eca`, `packages/Module`
- judgment per target:
  - ECA owns one concept, "what a package declares": publisher, source, category, and their sync. It holds half of the source
    aggregate: SCFD's `ContentSourceSettingsEntity` is the other half, SCFD's migrations own the tables (A-D2), and the engine
    works on a fifth type, `ContentSourceModel` (166 mentions), built from both. A source has five types (`ContentSourceSpec`,
    `ContentSourceEntity`, `ContentSourceSettingsEntity`, `ContentSourceModel`, `ContentSourceRegistration`), a publisher three
    and a brand; none shares a contract (`IContentPublisher`, `IContentSource` do not exist; world-packages § Forms of a model).
  - OMD owns organizations and brands, but its rules and tests live in ECA's kit (04-D5) and its data has no reader (10-7).
  - Platforms owns the platform vocabulary and also every network's constants (`PlatformAddressShapes`), which the social media
    family was created to own; that family references Platforms only and nothing of ECA, yet is named `Eca.SocialMedia.*`.
  - ORE, as staged here, owns nothing SCFD runs (10-5, 10-7).
  - Collection owns two concepts: fetching (ORE's) and collection (its own, unwired: 10-9).
- blockers, beyond 04-D2 and 04-D3: the cycle A-D5; the missing registry and model contracts; `IsRegistered` as host state on
  shared rows (A-D7, C-D4, 04-D1); the publisher key (10-18); Module composing ECA's store and sync inside `AddScfd`
  ([`ScfdModuleServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdModuleServiceCollectionExtensions.cs#L60-L63), C-C2).
- fix: the target shape below, layer 2.

#### 10-11 (medium) The generic engine carries named sources, one vertical and one market

- layer: `packages/Module`, `packages/Abstractions`
- where:
  - sources: [`ModulePostBroker.Duplicates.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.Duplicates.cs#L113-L114) (Instagram and Facebook CDN suffixes),
    [`PostgresPostSearchRepository.RealEstate.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Search/PostgresPostSearchRepository.RealEstate.cs#L14) (`birbir.ad.v1`),
    [`ApplicationDeadlines.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Extraction/ApplicationDeadlines.cs#L21) (`afisha` evidence).
  - vertical: listings and real estate in the contract (`Extraction/ListingEnums.cs`, `ListingProjection.cs`, `IListingFieldMap.cs`,
    `Search/RealEstateSearchFilter.cs`, `ListingSearchFacts.cs`) and in Module (`PostExtraction/RentalTerm*.cs`, `ListingAnswer.cs`,
    `Subjects/ListingIdentity.cs`, `Extraction/ListingSchemaMapper.cs`): 67 files, about 3,500 lines.
  - market: [`PipelineConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Pipelines/PipelineConstants.cs#L10) and [`Sources/ContentSourcePostDates.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourcePostDates.cs#L10) (`Asia/Tashkent`),
    [`ExtractionRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Extraction/ExtractionRules.cs#L75) (any unknown currency becomes `UZS`), [`PhoneScrub.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Tagging/PhoneScrub.cs#L16)
    (Uzbek numbers), [`Extraction/ExtractionRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Extraction/ExtractionRules.cs#L128-L136) (`uz`, `ru`, `en` only).
- effect: a second market or a third subject type edits the engine; a source package cannot carry its own media or dedup rule.
- fix: three seams the engine reads and never names: a source's media-address rule on its package (beside `ContentSourceMediaHosts`),
  a vertical pack per subject type (field map, extraction prompt, identity, search facets), and a market profile (time zone,
  currency, phone shape, languages) on the content source or its platform, where the real-world model already puts "market".

#### 10-12 (low) The step seam offers a raw client the rules forbid

- layer: `packages/Abstractions`
- where: [`IStepContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Steps/IStepContext.cs#L25) -- `HttpClient Http { get; }`, "a direct client". No step broker reads
  it; the test doubles throw from it with "The broker must use its policy-aware fetcher"
  ([`GenericStepBrokerTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Unit/Readers/GenericStepBrokerTests.cs#L469)). [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L44-L45) allows `IPageFetcher`, `IFetchHostGate` or
  collectors only.
- fix: delete the member and the client `EngineStepContext` builds for it ([`EngineStepContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/EngineStepContext.cs#L32)).

### Forms 1, 2 and 3

#### 10-13 (high) The three forms cost more than their consumers use

- layer: `packages/Client`, `packages/Testing`, `packages/Abstractions`, `tests/Scfd.Tests.Conformance`, `F/packages/fe-scfd`
- demand: [`product.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/product.md#L22-L24) -- Form 1 "implemented locally", Form 2 "no self-hosted consumer yet", Form 3 serves Events and
  Haven. No project on this machine outside R references a `WoD.Sdk.Beta.Be.Scfd.*` package. Events, the first consumer, reads
  SCFD through its own `IHttpClientFactory` feed and mapper (`wod-sdk-beta.events/…/packages/Module/Intake/ScfdObservationFeed.cs:10`,
  `ScfdEventMapper.cs:15`) and pins the wire with golden pages (`B/tests/Contract/`); Haven has its own `HarvestOlxClient`
  (`engineering/planning/version-track/v0.4/v0.4.md`, Iteration 22).
- rule: capability-forms § Forms -- "must start with the cheapest form a named consumer needs now" and "must add a form when a
  named consumer needs it".
- cost carried for forms nobody takes: fakes and suites 7,110 lines, Client 840, the conformance tier 1,543; about 1,200 lines of
  rules hoisted into the contract so Module and the fakes agree (`Delivery/SelectorRules.cs` 254, `Sources/ContentSourcePostQuerySelection.cs`
  with ten internal types, `Sources/ContentSourceSummaryRules.cs` 160, `Subjects/SubjectQueryRules.cs` 111), shared through
  `InternalsVisibleTo` (`B/packages/Abstractions/*.csproj:24-25`); a hand-written TypeScript mirror (`F/packages/fe-scfd/src/contracts`,
  21 files, 2,808 lines) with no check against the C# types.
- where the forms diverge today: 10-1 (search), 10-2 (media), authorization (10-3), processing reruns and budgets (host
  Infrastructure over internal commands), source declaration (internal), the marketplace, Ocharo and `api/ai` routes (service only).
- what pays: the HTTP wire with its golden-page contract test, and the eight broker suites as engine regression tests.
- fix: one consumer contract and one client. `Scfd.Delivery.Abstractions` becomes the package a product takes: the pull feed,
  subscriptions and selectors, the post envelope, subject reads, post search. `Scfd.Client` implements exactly that, and Events
  and Haven replace their own feeds with it (their golden pages become its conformance data). The console and operator API is
  the host's API, mirrored by `fe-scfd` and by no .NET form. Fakes exist for the consumer contract only; the rest of
  `packages/Testing` becomes engine test fixtures.

#### 10-14 (medium) The HTTP API is not a mirror of the contract

- layer: `packages/Hosting`, `service/Scfd.Api`
- where: capability-forms § Layout -- "must keep the service's HTTP API a mirror of the contract". Routes with no contract member:
  processing (`B/service/Scfd.Api/Processing/`), image policy and assets (`Media/`), marketplace and Ocharo setup, `api/ai`, the
  console configuration. Contract members with no route by design: source declaration. `engineering/architecture/contract.md` documents the
  host routes in the contract doc (§ Source host, 75 lines) because no other place holds them.
- fix: follows 10-13: the mirror rule applies to the consumer contract; the operator API gets its own lead doc and its own
  wire snapshot (10-M4).

### Core (`wod-sdk-beta.be`) candidates beyond review D's list

#### 10-15 (medium) Eleven generic pieces still live in SCFD

| Piece in SCFD | Core today | Verdict |
|---|---|---|
| strict enum JSON converters, `B/packages/Abstractions/Serialization/*` (5 files, 151 lines) | `Web/Json/StrictStringEnumJsonConverter.cs`: same shape, `internal`, in the ASP.NET-bound package | move a public family (as-declared, camel, snake, kebab) to the kernel; delete both copies |
| `SnakeCaseNames`, `EnumSnakeCaseNames<T>` staged for the kernel | `Foundation/Naming/{CaseMapper,EnumNameMapper}` | do not add a second mapper: move core's down to the kernel (10-P1) |
| `CursorPage<T>`, `B/packages/Abstractions/Delivery/CursorPage.cs` | `Web/Contracts/Paging/TokenPageDto`, not in the kernel | one cursor page type in the kernel's `Foundation/Paging` |
| `ToAppResult`, `B/packages/Module/ApiOperations/Results/ApplicationResultExtensions.cs` | none; `Result<T>` and `AppResult<T>` are both core's | move beside `AppResult<T>` |
| HTTP answer to `Result<T>` mapping, twice in one package: [`ApiRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Registration/ApiRegistrationBroker.cs#L95-L112) and [`Delivery/ScfdDataHttp.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ScfdDataHttp.cs#L20-L55) | none | one core `Http` reader for core's own envelope and problem body; every domain `Client` uses it |
| `StoreJson`, `B/packages/Module/Persistence/StoreJson.cs` (68 call sites, wire options) | `Foundation/Serialization/StoredJsonOptionsFactory` | adopt core's stored preset (03-D4) |
| `SqlExtensions`, `B/packages/Module/Persistence/SqlExtensions.cs` (Npgsql command helpers) | `Data/Dapper/*` | move to core Data, or adopt Dapper's parameters throughout |
| `PostgresServer`, `B/tests/Shared/PostgresServer.cs` | `Testing/Containers/Postgres/PostgresFixture.cs` | adopt core's; extend it with the shared-server option if that is the gap |
| image-run skip framework, `B/tests/Scfd.Tests.Conformance/Skipping/*` | none | core `Testing`: every domain repo owes `conformance.yml` against its image |
| `tools/InterfaceDocumentation` (WODDOC001, WODDOC002) | none | an SDK analyzer package: the comment budget is a workspace rule, not SCFD's |
| `B/tools/run-backend-tests.py` and the hand-listed tiers | none | the shared delivery workflow derives tiers from the solution (04-2 is the cost of the list) |

- also by belonging, outside core: tenants, API keys and scopes (`B/packages/Abstractions/Tenants/*`, six of the 14
  `IRegistrationBroker` members, `B/packages/Module/ApiKeys/`) are machine-client identity. Decide whether Identity owns them
  before the registry broker is rebuilt (10-17).

### Domain model

#### 10-16 (high) One concept under several names

- layer: glossary, contract, console
- a part of a source that is collected:
  - category: `OlxExternalCategoryType` member with a route (ECA rows);
  - section, declared: `ContentSourceSectionDefinition` (`B/packages/Abstractions/Sources/IContentSourceSectionCatalog.cs`);
  - section, shown: `ContentSourceSectionModel`, "one pipeline over it", keyed by `PipelineId`
    ([`ContentSourceSectionModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceSectionModel.cs#L3-L6)); the console passes a pipeline id as `section`
    ([`SubscribersPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L36));
  - scope: `PipelineScope` (URL and parameters);
  - catalog entry "channels or searches" (`B/packages/Abstractions/Sources/IContentSourceCatalog.cs`);
  - the real-world model's open "space" and "surface" ([`real-world-model.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L98) · [L114](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L114)).
- who receives posts: `Tenant` in the contract and the store (41 identifiers, 152 files), "subscriber" in the console
  ([`SubscribersPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L17) · [L45](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L45) · [L70](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L70) render `tenants`), "consumer" and "product" in the docs; `Subscribers` on the section model is
  a count of subscriptions.
- code that reads one site: reader, adapter (`ISourceAdapter`, `ScfdAdapters.*`), registry ("one `Scfd.Sources.{Registry}` per
  registry"), source (`sources/`), "source package" (10-8).
- rule: [`glossary.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/glossary.md#L5) -- "One term per concept across the UI, the contracts and the docs"; it defines the stages only.
- fix: the glossary names each concept once before the rebuild starts: category (the declared node), pipeline (the collected
  scope, a set of categories), subscriber (the receiving product; `Tenant` retires), source package and reader. `Section`,
  `Scope` as a noun for the same thing, and `Catalog entry` for a publisher's switch get one of those names or a definition
  that separates them.

#### 10-17 (medium) One name over several concepts

- `Sources`: the ECA family (`engineering/development/sources-family.md` title and `IsSourcesFamily`, which also flags Collection,
  [`Directory.Build.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L29)); the namespace `WoD.Sdk.Beta.Be.Scfd.Sources` of the console's overview models; the package
  `Scfd.Sources.Olx`; the folder `sources/` that holds readers and the Collection family.
- `Catalog`: an instance's switchable sources (`IContentSourceCatalog`, `catalog_sources`), a source's section list
  (`IContentSourceSectionCatalog`), a platform's catalog and its taxonomy.
- `Pipeline`: SCFD's stored pipeline with schedules and runs, and the Collection family's in-memory
  `SourceCollectionPipeline*` (10-9).
- `Registry`: a site's package, a product's source list (`OcharoContentSourceRegistry`), "the registry broker", the package feed.
- `Registration`: `IRegistrationBroker`, which is three brokers (tenants and keys, sources and publishers, pipelines);
  `ContentSourceRegistration`; `Eca.Registration` (the sync); `IsRegistered` (declared by this host).
- `Domain`: `packages/Domain`, `service/Scfd.Domain`, `Eca.Domain`, the tag taxonomy node (`SectionImpliedTags.Domain`,
  `real-estate/apartments`) and "domain repo".
- `Retired`: `IsRegistered = false`, `ContentSourceStatus.Retired`, and a `[Retired]` category member (04-D1).
- fix: split `IRegistrationBroker` into access, source registry and pipeline brokers; keep `Pipeline` for the engine's alone;
  rename the tag node (`Topic` or `Vertical`); the glossary lists every word above with its one meaning.

#### 10-18 (medium) A publisher is keyed as an organization and shaped as a brand

- layer: `to-extract/eca/packages/Abstractions`, `to-extract/omd`
- where: `ContentPublisherSpec.Key` is an `OrganizationKey`, "one to one"
  ([`ContentPublisherSpec.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentPublishers/Models/ContentPublisherSpec.cs#L8-L12)), while its name, description and
  logo come from a brand (`…/Extensions/ContentPublisherExtensions.cs:17-32`), which has its own key.
  [`real-world-model.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L54) maps the publisher to "a brand, linked to a legal entity", and [L120](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L120)
  lists the clash with the post role "Publisher" (the account) as open.
- reproduction: organization `meta` with brands `instagram` and `facebook`: both `ToContentPublisherSpec(meta)` calls return
  `Key = meta`. Inside one package `KeysUnique` refuses the pair; across two packages the sync keeps whichever registered first
  and files the other brand's sources under it (04-D6).
- fix: the publisher is the brand: `ContentPublisherSpec.Key` is a typed `BrandKey` (04-D11) and carries `OrganizationKey` as a
  reference (world-packages § References); the post role keeps "publisher account" until the account concept exists.

#### 10-19 (medium) Missing concepts

- a platform record for a website: OLX, Afisha and every marketplace are `PlatformInstanceType.Other`
  ([`OlxSourceAdapter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/OlxAdapter/OlxSourceAdapter.cs#L70)); `IPlatform` has one implementation, Instagram, that nothing reads (10-7).
- account: a Telegram channel and an OLX catalog are both a `ContentSource` with a URL; the model's `AccountKey` and `CategoryKey`
  are open points ([`real-world-model.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L114)).
- registry and model contracts (10-10); market and vertical (10-11).
- one carrier for a source's on/off: `IsRegistered` (ECA), `ContentSourceStatus` with six members, pipeline status and auto-off
  all describe it, while CLAUDE.md:48-50 says "a source is on or off" and that no route writes a source's state;
  [`architecture/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L26) · [L38-L39](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L38-L39) · [L57](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L57) still specifies `permission`, `pendingApproval` and `isPaused` (05-16, v0.4 Iteration 22).
- fix: decide each in the glossary pass; none needs code before its layer is walked.

### Top 10 structural risks, ranked

1. Two source models, the matured one unwired (10-9): the rebuild can polish the wrong half.
2. The contract is not the boundary (10-3) and the main family has no layer rule (10-M1): any change can couple more.
3. Release freeze: 9 of 11 packable packages cannot ship until every target is extracted (04-D2); only `Scfd.Domain` and
   `Scfd.Delivery.Abstractions` pass `verify-release-packages.sh` by construction.
4. Forms ahead of demand and diverging (10-13, 10-1, 10-2): about 10,000 lines kept in step by hand for no consumer.
5. Vocabulary (10-16, 10-17): every rename sweep so far (Harvest, containers, post sources) left residue (02-18, 04-DD*).
6. Schema ownership crosses every boundary: SCFD's set holds ECA's tables (A-D2) and the host's (10-2); two access stacks
   write one aggregate (B-D3, 03-D3); 91 files of history (03-D1).
7. Seven targets for 6,200 lines, three empty, one cycle (10-7, A-D5).
8. Fetching duplicated against the live ORE repository (10-5): fixes land in code due for deletion.
9. Sources, a vertical and a market inside the generic engine (10-11); Module is one 28,144-line assembly.
10. Docs and lists kept by hand: the package set differs between CLAUDE.md, `package-registry.md`, `architecture.md`, `eca.md`
    and `sources-family.md` (10-DD1, 04-DD1, 04-DD2, 04-DD11, 05-20), and the CI tier lists miss a tier (04-2).

### Target shape and the order of layers to walk

Each layer is confirmed, guarded and released before the next starts; a layer's guard and architecture facts land with it.

| # | Layer | Final shape |
|---|---|---|
| 0 | Vocabulary | the glossary of 10-16, 10-17 and 10-19; no code |
| 1 | Core kernel | the staged enum, key and test-kit pieces landed in `WoD.Sdk.Beta.Be.Abstractions` and `.Testing`; one case mapper and the strict enum converters in the kernel; a framework-free Data package (A-D6, 04-D8, 05-15); review D's repository base; 10-15's rows |
| 2 | World contracts | one target, two families: OMD (organization, brand, typed keys, registry contract, its own test kit) and Platforms (platform records, websites included; read methods; network constants) |
| 3 | ECA | `Abstractions` (`IContentPublisher`, `IContentSource`, specs, package declaration, registry contract), `Aggregates` (entities, repositories, validators), `Persistence` (mapping, closed category mapping, its own schema contract), `Registration`, `Testing` with the repository conformance (D) |
| 4 | Fetch | ORE and Browser pinned; no fetching code in SCFD (10-5) |
| 5 | Source packages | `Scfd.Sources.{Registry}`: content package, categories, reader, collection broker, media and dedup rules; OLX first, then Afisha; the other 15 follow the same mould or are removed |
| 6 | Engine families, in dependency order | Registry (pipelines, schedules) · Collection (runs, steps over the collection broker) · Posts · Delivery · Processing (tags, extraction, budget, reruns) · Subjects · Search · Media; each a folder family with its contract slice, repositories and a squashed baseline (03-D1); vertical packs and the market profile as inputs |
| 7 | Contracts | the consumer contract (`Scfd.Delivery.Abstractions`), the source author's contract (`Scfd.Collection.Abstractions` with the step seams), the operator API owned by the host |
| 8 | Forms | `Scfd.Client` over the consumer contract; Hosting holds the application layer; conformance on Module and Client |
| 9 | Hosts | `service/Scfd.Api` composes and adds verbs; product presets leave (v0.4 Iteration 15) |
| 10 | Frontend | `fe-scfd` contracts checked against the wire snapshots |
| 11 | CI and docs | tiers derived from the solution; `package-registry.md` generated from the graph |

Layers 1 to 3 are what unfreezes the release line; layer 6's first family is where 10-9 is settled, so layers 5 and 6 are
walked as one vector for OLX (category, section, pipeline scope, collection step) before any other source.

## Doc drift

Not repeated here: 04-DD1..DD11 (to-extract docs, root docs, registry rows, v0.4 frozen paths), 05-19..05-23, 02-18.

- `10-DD1` (medium) `engineering/architecture/architecture.md`: [L36](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L36) describes `sources/{Abstractions,Aggregates,Olx,Validation}`, folders that no
  longer exist; the graph ([L10-L20](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L10-L20)) and the project table ([L28-L48](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L28-L48)) have no `delivery/` and no `to-extract/` row, although 24 of
  the 62 non-test projects live there; [L32](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L32) lists no `ContentPublishers/` lane though the folder holds a lead doc.
- `10-DD2` (medium) `engineering/architecture/real-world-model/real-world-model.md`: [L56](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L56) and [L115](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L115) describe `PostSourceType` and
  `PostSourceTypeMapping`, and [L71](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L71) says websites are all `Web`; no such identifier exists in code (`PlatformInstanceType.Other`
  replaced it). [L128-L130](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L128-L130) still lists the WoD rename and an `11.0.11-beta` re-pin as open.
- `10-DD3` (medium) [`architecture/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L26) · [L38-L39](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L38-L39) · [L57](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L57) specify a source's `permission`, `pendingApproval over an open or granted
  source` and `isPaused`, against CLAUDE.md:48-50 (2026-12-14: no permission or authorization state, no route writes a
  source's state). One of the two is wrong for the reader.
- `10-DD4` (low) ORE: [`ore.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/ore/ore.md#L5-L7) and [`package-registry.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L57) say the repository does not exist yet
  and that its content "is not decided"; it exists with 13 packages, `WoD.Sdk.Beta.Be.Ore.Testing` among them. [`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L384)
  names three packages.
- `10-DD5` (low) Social media's target: [`package-registry.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L37) and [`social-media.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/SocialMedia/social-media.md#L3)
  say "its own repository"; [`eca.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/eca.md#L32) and [`social-media.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/SocialMedia/social-media.md#L23) say it is part of ECA.
- `10-DD6` (low) [`posts/posts.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/posts/posts.md#L13) references "Parties" (renamed OMD 2026-12-12); [`be.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/be/be.md#L8-L10) has a
  two-column header over a three-column separator, and its Naming list omits `SnakeCaseNames` and `EnumSnakeCaseNames`.
- `10-DD7` (low) `engineering/architecture/package-registry.md`: the Hosting row ([L14](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L14)) omits `Identity.Auth` and `Files.Client`
  (`B/packages/Hosting/*.csproj`); the reader rows give Afisha "Abstractions, AngleSharp" though it takes the ASP.NET framework for
  its package registration (`B/sources/Afisha/*.csproj:6`), and Instagram and Telegram omit the social media reference; [L134-L135](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L134-L135)
  pin Files and AI at `11.0.0-beta` against `11.0.4-beta` and `11.0.6-beta` ([`Directory.Packages.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Packages.props#L13-L14)).
- `10-DD8` (low) [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L29) lists ECA's packages as `Abstractions`, `Aggregates` and `Validation`.
- `10-DD9` (low) [`Directory.Build.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L40-L54): the comment says the global usings let code "compile unchanged"; two of the six
  ([L52-L53](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L52-L53), `WoD.Sdk.Beta.Be.Eca.ContentSourceCategories`, `…ContentPublishers`) import namespaces that hold no type, since
  every ECA type sits one level deeper (`.Models`, `.Constants`, `.Entities`). Remove both; replace the other four with
  explicit usings, since the stage allows the break.
- `10-DD10` (low) [`glossary.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/glossary.md#L5) claims one term per concept and defines three stage names; see 10-16.

## Missing tests

- `10-M1` (high, Architecture tier) Layer rules for the SCFD family. `B/tests/Scfd.Tests.Architecture` holds naming facts only (3 files,
  72 lines), and `B/Directory.Build.targets` guards every family but this one. Add, as reflection facts and MSBuild targets:
  the contract carries no framework reference and no third-party package; `Scfd.Domain` is BCL-only; `Scfd.Client` references
  no Module, Hosting or EF assembly; Module references no reader and no host; a reader references the contract and its parser
  only, with no `HttpClient`, Npgsql or EF type; `service/Scfd.Application` references no Infrastructure or Persistence;
  `InternalsVisibleTo` from a package names test tiers only (fails today: 10-3).
- `10-M2` (medium, Conformance tier) Form parity: every public `I*Broker` in the consumer contract resolves from `AddScfd()` and
  from the Client's `AddScfd…Client` calls; fails today on 10-1.
- `10-M3` (medium, Unit tier) Snake-case parity over every enum (10-P1).
- `10-M4` (medium, E2E tier plus `F/`) A wire snapshot per route, written by the E2E tier and read by a `fe-scfd` contract test, as
  `B/tests/Contract/` already does for `wod.event.v1`; nothing ties `F/packages/fe-scfd/src/contracts` to the C# models today.
- `10-M5` (medium, Conformance tier) A pull returns a non-null `fileRef` after the media worker ran, on Module and on Client (10-2);
  today only [`PullDeliveryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Delivery/PullDeliveryTests.cs#L166) covers it, over a hand-inserted row.
- `10-M6` (low, Unit tier) The package checks run on the set the host composes: resolve `IEnumerable<ContentPackageDeclaration>` from
  `Scfd.Api`'s services, not from a hand-kept pair ([`ContentPackageDeclarationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/ContentPackageDeclarationTests.cs#L14-L18) · [L31](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/ContentPackageDeclarationTests.cs#L31)); see 04-D6.
- `10-M7` (low, CI) Every test project in `Scfd.BackendServices.slnx` is named by `publish-docker-image.yml` and by
  `publish-packages.yml`; fails today (04-2).
- `10-M8` (low, Architecture tier) `EnumNamingTests` reads the `WoD.Sdk.Beta.Be.Scfd*.dll` files in its output folder, and the tier
  references Module only, so Client, Hosting, Testing, every reader and `sources/Module` are unchecked. Reference them. No
  enum breaks the rule today (static scan of every production project).

## False positives

- "The project graph has a cycle." It has none: a depth-first walk over all 84 csproj files finds no cycle. The only cycle
  is between targets (A-D5).
- "The solution misses projects." `Scfd.BackendServices.slnx` lists exactly the 84 projects on disk.
- "To-extract namespaces carry `.ToExtract`, so extraction renames code." No namespace does; every package is rooted at its
  target (`WoD.Sdk.Beta.Be.{Eca,Omd,Platforms,Posts,Countries,Ore}`, the kernel pieces at `WoD.Sdk.Beta.Be.Foundation.*`).
  [`eca.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/eca.md#L20) naming a `…Eca.Testing.ToExtract` namespace is a doc slip.
- "The Registration suite has no Client runner." It has: [`RegistrationConformanceTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Registration/RegistrationConformanceTests.cs#L30).
  The eight broker suites run as [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L32-L34) says (seven on Module, Client and the fake; `ScfdReadBrokerConformance` on two).
- "`packable-projects.sh` could list a to-extract project, since it greps the csproj." Every to-extract csproj carries the
  literal `<IsPackable>false</IsPackable>`; the script yields the 11 expected projects.
- "Module referencing `Eca.Persistence` and `Eca.Registration` breaks 'never another domain's implementation'." It is the
  own-store way of world-packages § Serving; the open point is who composes them (C-C2), not the reference.
- "`Scfd.Tests.Conformance` and both E2E tiers reference the host, a tier leak." They boot it by design ([`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L38-L40));
  the leak is the unit, integration and migrations tiers (10-8).
- "`Scfd.Testing` references core." Declared in [`package-registry.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L15).
- "The social media projects break the one-way rule by sitting under ECA." They reference Platforms only; the fault is the
  name and the grain (10-6, 10-10), not a reference.
- "`HttpClient` in the Collection contract is I/O in a contract." `IFetchTransportLease.Client` and `IFetchClientFactory` are
  the transport seam itself; only `IStepContext.Http` is wrong (10-12).
- "Readers do their own I/O." No reader project names `HttpClient`, a socket or a file API; `InstagramQuotaHandler` is a
  delegating handler on the leased client.
- "Brokers hold SQL." Outside `ModuleRegistrationBroker` (A-D9, B-P3) no broker file holds a statement; the 30 repositories do.

## Checked, nothing found

- Package graph: every project reference of every guarded project fits its target in `B/Directory.Build.targets` (Collection,
  Delivery, ECA contract, aggregates, persistence, registration, social media, OMD, Countries, Platforms, Posts, ORE, be).
- Contract purity: no DI, options, configuration, Npgsql or EF type in `packages/Abstractions`, `sources/Collection.Abstractions`
  or `delivery/Abstractions`.
- Product names: no Ocharo, Haven or marketplace identifier in `packages/*` or the Collection family (the source names of
  10-11 are the only leaks).
- Module's internal size: the largest file is 749 lines (`Subjects/SubjectResolver.cs`); no lane folder exceeds 3,942 lines.
- Family namespaces: Collection, Delivery and the SCFD contract keep their documented roots.
- `service/` references: Application takes the contract and its Domain only; Infrastructure and Persistence take Application.
- Not covered here, left to the area reviews: the internals of each Module lane (02), migrations and mappings (03), the ECA
  sync and kits (04), fetching and readers (05), and the frontend beyond the contract mirror's existence.
