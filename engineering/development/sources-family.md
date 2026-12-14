# Sources family

*Last updated: 2026-12-13*

`WoD.Sdk.Beta.Be.Eca.*` (ECA, External Content Access) is the registry-neutral base package family, bound for the `wod-sdk-beta.eca` repository and shaped as it under `B/to-extract/eca`: the publishers, sources and categories a registry
declares, with no collection seam and no SCFD store, run, post or delivery type. A product injects one registry (OLX) without SCFD; SCFD
(`WoD.Sdk.Beta.Be.Scfd.*`) builds on the family one way, never back. Developer, 2026-11-29: "split now so that
we'll have strict separation".

Code: `B/to-extract/eca/packages/Abstractions` (`WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`) and `B/to-extract/eca/packages/Aggregates`
(`WoD.Sdk.Beta.Be.Eca.Aggregates.ToExtract`), both on the namespace root `WoD.Sdk.Beta.Be.Eca`, their tests
in `B/to-extract/eca/tests/Eca.Tests.Unit` and `B/to-extract/eca/tests/Eca.Tests.Architecture`; `B` =
`engineering/codebase/scfd.backend-services`. The family order is Sources, Collection, Delivery: `Scfd.Collection` is its own
family after Sources, and `Scfd.Delivery`, the feed-delivery and querying side, comes after both (below). A family references
only the families before it and the SDK.
Developer, 2026-12-10: the run-stage seams move out of Sources into `Scfd.Collection.Abstractions` ("confirmed let's move now, we'll
refine later"); types and members are unchanged, and the namespaces `Scfd.Sources.{Challenges,Collection,Fetching,Readers,Rendering}`
became `Scfd.Collection.{same}`.

## Packages

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract` | `to-extract/eca/packages/Abstractions` | contract | the kernel `WoD.Sdk.Beta.Be.Abstractions`, `WoD.Sdk.Beta.Be.Files.Abstractions` and `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract` (the post source type and read method), `WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract` (`OrganizationKey`) and `WoD.Sdk.Beta.Be.Ore.Urls.ToExtract` (the URL helpers) | `ContentPublishers` (`Models/ContentPublisherSpec`, `ContentPublisherConstants`) · `ContentSources` (`Models/ContentSourceKey`, `Models/ContentSourceSpec`, `ContentSourceConstants`, family and posture vocabularies) · `ContentSourceCategories`; no collection, reader, fetching, challenge or rendering seam |
| `WoD.Sdk.Beta.Be.Eca.Aggregates.ToExtract` | `to-extract/eca/packages/Aggregates` | aggregates | Eca.Abstractions, the kernel `WoD.Sdk.Beta.Be.Abstractions`, `WoD.Sdk.Beta.Be.Data.Abstractions` | `ContentPublishers.Entities` (`ContentPublisherEntity`, keyed by an `OrganizationKey`; `Scfd.Module` maps it to `scfd.content_publishers`). Entities with their repositories and validators; no repository or validator yet |
| `WoD.Sdk.Beta.Be.Scfd.Sources.Olx` | `sources/Olx` | edge | Eca.Abstractions, Scfd.Collection.Abstractions, Scfd.Collection, AngleSharp | OLX Uzbekistan: `OlxSourceCollectionBroker` with `OlxGetAllRequest`, `OlxCaptureReader`, `OlxUrls.IsHost`, `OlxSourceFields`, `OlxCategories` |

- Planned, each in `sources/{Name}`: `Scfd.Sources.Playwright`, one `Scfd.Sources.{Registry}` per registry still inside its
  `ScfdAdapters.*` project.
- `Scfd.Module`, `Scfd.Sources.Olx` and `ScfdAdapters.Integrations` reference `Scfd.Collection`.
- `Scfd.Module` references `Eca.Aggregates` and holds the entities' EF mapping and migrations.
  Its `PostgresContentPublisherRepository` owns publisher storage.
- `Scfd.Testing` and every source package's tests run the spec checks of `Eca.Testing`.
- `Scfd.Abstractions` references `Eca.Abstractions` and `Scfd.Collection.Abstractions`; every SCFD-side project gets
  the `WoD.Sdk.Beta.Be.Eca` `ContentSourceCategories` and `ContentPublishers` namespaces and the `Scfd.Collection` `Readers`, `Fetching`,
  `Challenges` and `Rendering` namespaces as global usings (`B/Directory.Build.props`), so SCFD code reads the types unqualified.
- `ContentPublisherModel` is not in the family: it lives in `Scfd.Abstractions`
  (`WoD.Sdk.Beta.Be.Scfd.ContentPublishers`) until a later layering analysis (developer, 2026-12-06).
- `Scfd.Abstractions` owns `ContentSourceRegistration` and `ContentSourceModel` for hosts. `Scfd.Module` owns
  `ContentSourceSettingsEntity` and its repository because the source row carries SCFD's catalog, retention and processing state.

## Collection family

`WoD.Sdk.Beta.Be.Scfd.Collection.*` is the Collection family, listed after Sources: the run-stage seams, and the edge that fetches
and collects, on the namespace root `WoD.Sdk.Beta.Be.Scfd.Collection` (the contract and the edge share it). Its tests are
`B/tests/Scfd.Collection.Tests.Unit` and `B/tests/Scfd.Collection.Tests.Architecture`.

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions` | `sources/Collection.Abstractions` | contract | Eca.Abstractions, the kernel `WoD.Sdk.Beta.Be.Abstractions` | `Collection` (`ISourceCollectionBroker`, `ISourceCollectionBroker<TRequest>`, `SourceGetAllRequest<TExternal, TInternal>`, `SourceCollectionItem<TExternal, TInternal>`, `SourceFailure`) · `Readers` (captures, `ICaptureReader`, link observations, `SourceLabels`, `SourceCurrencies`) · `Fetching` (`IPageFetcher`, transports, `FetchOutcomeType`, `FetchResourceUsage`, `RobotsPolicyType`) · `Challenges` · `Rendering` (`IBrowserRenderer`, `RenderNeedType`) |
| `WoD.Sdk.Beta.Be.Scfd.Collection` | `sources/Collection` | edge | Eca.Abstractions, Scfd.Collection.Abstractions, core `WoD.Sdk.Beta.Be`, the ASP.NET shared framework | `Collection` (static and browser-rendered collection brokers, page collectors) · `Fetching` (direct, paced, robots-aware fetching with decoding and metering, an in-memory host repository) · `Pipelines` (collection pipelines and checkpoints) · `Rendering` (the fetch host gate) · `AddSourceCollection` |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Testing` | `sources/Collection.Testing` | test kit | Scfd.Collection.Abstractions, Eca.Abstractions, `WoD.Sdk.Beta.Be.Testing` | `FakePageFetcher`, `FakeBrowserRenderer`, `SourceCollectionBrokerConformance` (the suite every collection broker passes) |

- Its seams (`ISourceCollectionBroker`, the readers, fetching, challenges, rendering) moved from `Eca.Abstractions` to
  `Scfd.Collection.Abstractions` (2026-12-10); the reading-delay constants moved to `ReadingPaceConstants` in `Scfd.Collection.Abstractions`, and the retention class to `RegistrationConstants`.
- must reference only `Eca.*`, `Scfd.Collection.*`, the kernel, core and the ASP.NET framework, never a `Scfd.*` engine package.
- must name a category by its enum member: a registry's request (`SourceGetAllRequest<TExternal, TInternal>`) and item
  (`SourceCollectionItem<TExternal, TInternal>`) carry the members, never a string or a ref, and a broker resolves them
  through `SourceCollectionBroker.CategoryRoutes<TExternal, TInternal>(request)` (an external through `EnumRetirements.CurrentOf`, so a retired one reads its live
  successors; an internal through `EnumRouteMap.RoutesOf`). A stored or wire value becomes a member once, at its edge, by
  `Enum.TryParse` (case-sensitive, defined members only). Developer, 2026-12-13: the enum member is the in-code reference
  to a category; the string ref model is gone.

## Delivery family

`WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions` opens the Delivery family, listed after Sources and Collection: the feed-delivery
and querying side. Packages are `WoD.Sdk.Beta.Be.Scfd.Delivery.{Layer}` on the namespace root
`WoD.Sdk.Beta.Be.Scfd.Delivery`, in `B/delivery/{Layer}`. Its tests will be `Scfd.Delivery.Tests.{Tier}`.
Developer, 2026-12-09: sources must not define how much a query returns; querying is delivery logic.

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions` | `delivery/Abstractions` | contract | nothing yet; at most the kernel `WoD.Sdk.Beta.Be.Abstractions` and `Eca.Abstractions` | `Posts.Constants` (`PostQueryConstants`: `DefaultPostsLimit`, `MaxPostsLimit`, `OverviewDays`) |

- `Scfd.Abstractions` references `Scfd.Delivery.Abstractions`: its post source overview contract defaults a query's limit to
  `PostQueryConstants.DefaultPostsLimit`, and `Scfd.Module`, `Scfd.Client`, `Scfd.Hosting` and `Scfd.Testing` read the limits through it.
- The delivery types already in `Scfd.Abstractions` (`WoD.Sdk.Beta.Be.Scfd.Delivery`) share the namespace root and
  stay there until a later split of the family.
- must reference only the SDK, `Eca.*`, `Scfd.Collection` and `Scfd.Delivery.*`, never an SCFD engine package.

## Layer rules

- must not reference any `Scfd.*`, `ScfdAdapters.*` or `SCFD.*` project, or any `WoD.Sdk.Beta.Be.Scfd.*`
  package, from an `Eca.*` project or an `Eca.Tests.*` tier, or from a `Scfd.Sources.Olx` or `Scfd.Collection.*` project (`Scfd.Collection` included) or a `Scfd.Collection.Tests.*` tier;
  the `Eca.*`, `Scfd.Sources.Olx` and `Scfd.Collection[.*]` names are the families', not the engine's. `Scfd.Delivery.*` is after them, so
  to them it is an engine package.
- must reference, from a `Scfd.Delivery.*` project or a `Scfd.Delivery.Tests.*` tier, only the SDK, `Eca.*`,
  `Scfd.Collection[.*]` and `Scfd.Delivery.*`: no other `Scfd.*`, `ScfdAdapters.*` or `SCFD.*` project and no other
  `WoD.Sdk.Beta.Be.Scfd.*` package.
- must give no `InternalsVisibleTo` from a `Scfd.Delivery.*` project to anything but `Scfd.Delivery.Tests.*`.
- must keep `Eca.Abstractions` to the kernel, Files abstractions, the social media abstractions (the post source type and read method), `Omd.Abstractions` (`OrganizationKey`) and `Ore.Urls` (the URL helpers). `ContentPublisherSpec.Logo` uses the Files
  package's `FileContentSpec`. The runtime supplies framework types. It references no `Scfd.Collection.*` project or package: the
  base layer knows nothing of collection.
- must keep `Scfd.Collection.Abstractions` to `Eca.Abstractions` and the kernel: no framework reference, third-party package
  or SCFD project.
- must keep `Eca.Aggregates` to `Eca.Abstractions`, the kernel and `WoD.Sdk.Beta.Be.Data.Abstractions`: no
  framework reference beyond the runtime, no third-party package, no ORM.
- must point `Eca.Aggregates` at `Eca.Abstractions`. Consumers can take
  the specification contract or choose the publisher entity according to their needs.
- must keep the entities' EF mapping and migrations in `Scfd.Module`.
- must keep a static broker free of `IBrowserRenderer`; only a `BrowserRendered` broker takes it.
- must give no `InternalsVisibleTo` from an `Eca.*` project to anything but `Eca.Tests.*`, nor from a `Scfd.Sources.Olx` or `Scfd.Collection[.*]` project to anything but `Scfd.Collection.Tests.*`.
- must release `Eca.*`, `Scfd.Sources.Olx`, `Scfd.Collection[.*]` and `Scfd.Delivery.*` on SCFD's `be-v*` line beside `Scfd.*`: one repository, one version line.

## Enforcement

| Check | Where | Catches |
|---|---|---|
| MSBuild error before references resolve | `B/Directory.Build.targets` | a forbidden project or package reference; an ECA or Collection contract, or aggregates, package, project or framework reference beyond its row (`CheckEcaContractReferences`, `CheckEcaAggregatesReferences`, `CheckCollectionContractReferences`); an `Eca.*` project reference beyond the SDK, its own packages and the social media and validation packages (`CheckEcaIsolation`); a foreign `InternalsVisibleTo` |
| `EcaSeparationTests` | `B/to-extract/eca/tests/Eca.Tests.Architecture` (`--filter FullyQualifiedName~EcaSeparation`; NetArchTest type rules, reflection for references and friend assemblies) | a built `Eca.*` assembly that references SCFD, a contract or aggregates reference beyond its row, the ECA contract referencing or using any `Scfd.Collection.*` assembly (`Contract_ShouldReferenceNoCollectionAssembly`, `Contract_ShouldNotUseAnyCollectionType`), a public type outside the namespace root, a foreign friend assembly |
| `CheckDeliveryFamilySeparation` | `B/Directory.Build.targets` | a `Scfd.Delivery.*` project or package reference on an SCFD engine project or package (the earlier families and its own are allowed); a foreign `InternalsVisibleTo`. The Collection check refuses the reverse |
| `CollectionDependencyTests` | `B/tests/Scfd.Collection.Tests.Architecture` | a Collection assembly reference beyond `Eca.*`, `Scfd.Collection.*`, the kernel, core and the ASP.NET framework (any `Scfd.*` engine package); a Collection contract reference beyond `Eca.Abstractions`, the kernel and the runtime; the Collection family or the OLX source referencing an SCFD engine assembly or opening internals beyond `Scfd.Collection.Tests.*` |
| `EntityNamingTests` | `B/to-extract/eca/tests/Eca.Tests.Architecture` | an ECA aggregates entity not named `*Entity`, singular |
| `verify-release-packages.sh` | `engineering/scripts/` | an `Eca.*` nuspec on any `Scfd.*` package; a `Scfd.Sources.Olx` or `Scfd.Collection[.*]` nuspec on a `Scfd.*` engine package (`Scfd.Delivery` included); a `Scfd.Delivery.*` nuspec on an engine package; the ECA contract or aggregates, the Collection contract, or the Delivery contract, on more than its row |

## Architecture tests

- `EcaSeparationTests`: the type rules are NetArchTest; the assembly-reference and `InternalsVisibleTo` rules stay in
  reflection, which NetArchTest cannot express. It checks every `WoD.Sdk.Beta.Be.Eca.*` assembly the tier
  references, so a new library joins by reference.
- Layer rules: no ECA assembly references SCFD; the contract takes the kernel, Files abstractions and the social media abstractions and no Collection
  assembly; the aggregates take the ECA contract, the kernel and the be data abstractions; internals open to the ECA tests.
- `Scfd.Collection.*` and the OLX source are SCFD's: the ECA tier references neither; their rules (no SCFD engine
  reference, internals open to the Collection tests only) are in `Scfd.Collection.Tests.Architecture`.
- `CollectionDependencyTests` is a reflection rule because it reads assembly references, which a type-level NetArchTest
  rule cannot see; the Collection assembly references the `Eca.*` and `Scfd.Collection.*` families, the kernel and core,
  the ASP.NET framework and the runtime, and nothing else; the Collection contract assembly references `Eca.Abstractions`,
  the kernel and the runtime, and nothing else.
- `EnumNamingTests` (ECA, Collection and SCFD tiers): the checked assemblies are the `WoD.Sdk.Beta.Be.Scfd*` (ECA tier: `WoD.Sdk.Beta.Be.Eca*`)
  ones in the tier's output folder, so a project the tier references joins by reference; the SCFD tier's list is the
  production assemblies, the ECA tier's the ECA packages, the Collection tier's
  `Scfd.Collection[.*]` and the OLX source (naming convention § Classification names).
- `EntityNamingTests`: every `IEntity` type ends with `Entity`, singular (entity convention § Type name); add an
  assembly when another project starts holding entities.
- `MappedEntityNamingTests`: the EF model is built from the provider options alone, as `AddScfd` configures them; the
  host is never dialled.

## Fetch and category tests

- `FetchWireTests` runs the fetch handler over real sockets against a local HTTP/1.1 server, so the encodings, the wire
  byte counter and the connection pool are the runtime's own, not a script's; `SharedClientRoutes` reaches the server
  through one client that outlives each fetch's lease, as a shared proxy client does.
- `FetchEncodingTests`: every Post FollowUp Capture fetch asks for `gzip` and `br`, meters the bytes on the wire and
  reads the decoded body under the size limit; the downstream sees the bytes an unencoded reply would have carried.
- `PacedFetchTests`: a request that carries a pipeline's own pace reserves its start under the host lock, sends outside
  it and records its result under a fresh, short lock; every other request behaves as it did.
- `ChallengeDetectorCompositionTests`: a registry's detectors read behind the generic one, once each, and a page only
  they flag pauses the host.
- `OlxCategoryConformanceTests` inherits `ContentSourceCategoryConformance`, whose facts check the attributes on
  the enum members, so the kernel enum readers trust them on OLX's enums; `OlxCategoriesTests` pin what the readers give on them.
- the `Enum*ChecksTests` (core test kit, `EnumRouteMapChecksTests` for the route-map rules) and `ContentSourceCategoryConformance` (ECA test kit) pin the declaration rules,
  a passing and a broken declaration per rule; the readers' own behavior is pinned once, in the core `Enum*Tests`.

## Release

- `B/Directory.Build.props` packs `delivery/` projects named `WoD.Sdk.Beta.Be.Scfd.Delivery.*` and `sources/` projects named `WoD.Sdk.Beta.Be.Scfd.Sources.Olx` and `WoD.Sdk.Beta.Be.Scfd.Collection[.*]`, and the `to-extract/{target}/packages` projects (`WoD.Sdk.Beta.Be.Eca.*` among them); the other `sources/`
  projects stay image-only: the `ScfdAdapters.*` readers not yet split, and the OLX adapter in `sources/OlxAdapter`.
- `engineering/scripts/packable-projects.sh` prints the packable set; `publish-packages.yml` packs it, runs
  the `Eca` and `Scfd.Collection` unit and architecture tiers in the package gate and, while publishing is paused (manual dispatch only), releases nothing on a change under `sources/` or `delivery/`.
- A new `Eca.*`, `Scfd.Collection[.*]` or `Scfd.Delivery.*` package id is created in the GitHub Packages feed by its first push with the workflow's `GITHUB_TOKEN`; no registry policy exists.
