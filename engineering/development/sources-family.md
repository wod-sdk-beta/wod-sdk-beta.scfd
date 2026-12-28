# Sources family

*Last updated: 2026-12-23*

`WoD.Sdk.Beta.Be.Eca.*` (ECA, External Content Access) is the registry-neutral base package family, bound for the `wod-sdk-beta.eca` repository and shaped as it under `B/to-extract/eca`: the publishers, sources and categories a registry
declares, with no collection seam and no SCFD store, run, post or delivery type. A product injects one registry (OLX) without SCFD; SCFD
(`WoD.Sdk.Beta.Be.Scfd.*`) builds on the family one way, never back. Developer, 2026-11-29: "split now so that
we'll have strict separation".

`B` denotes `engineering/codebase/scfd.backend-services`.
[ECA](../codebase/scfd.backend-services/to-extract/eca/eca.md) holds the portable projects and their tests.
The family order is Sources, Collection, Delivery. A family references only earlier families and the SDK.
Developer, 2026-12-10: the run-stage seams move out of Sources into `Scfd.Collection.Abstractions` ("confirmed let's move now, we'll
refine later"); types and members are unchanged, and the namespaces `Scfd.Sources.{Challenges,Collection,Fetching,Readers,Rendering}`
became `Scfd.Collection.{same}`.

## Packages

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract` | `to-extract/eca/packages/Domain` | domain | BCL | `ContentSourceReadMethod` |
| `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract` | `to-extract/eca/packages/Abstractions` | contract | Eca.Domain, kernel and staged kernel, Files, OMD and Platforms abstractions | Publisher and source specs, keys and access models, `ContentPackageDeclaration`, `ContentSourceCategoryBinding` |
| `WoD.Sdk.Beta.Be.Eca.Testing.ToExtract` | `to-extract/eca/packages/Testing` | test kit | Eca.Abstractions, staged kernel and ORE test kits | Publisher, source and category conformance |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia[.{Network}].Abstractions.ToExtract` | `to-extract/eca/packages/SocialMedia` | contract | Platforms abstractions; the aggregate references the eight network projects | Each social network's host and network constants |
| `WoD.Sdk.Beta.Be.Scfd.Sources.Olx` | `sources/Olx` | edge | Eca.Abstractions, Scfd.Collection.Abstractions, Scfd.Collection, AngleSharp | OLX Uzbekistan: `OlxSourceCollectionBroker` with `OlxGetAllRequest`, `OlxCaptureReader`, `OlxUrls.IsHost`, `OlxSourceFields`, `OlxExternalCategoryType`, `OlxInternalCategoryType` |

- Planned, each in `sources/{Name}`: `Scfd.Sources.Playwright`, one `Scfd.Sources.{Registry}` per registry still inside its
  `ScfdAdapters.*` project.
- `Scfd.Module`, `Scfd.Sources.Olx` and `ScfdAdapters.Integrations` reference `Scfd.Collection`.
- [Scfd.Module](../codebase/scfd.backend-services/packages/Module/ContentPackages/content-packages.md) owns
  publisher, source and category storage and startup sync. A registry package supplies declarations alone.
- `Scfd.Testing` and every source package's tests run the spec checks of `Eca.Testing`.
- `Scfd.Abstractions` references `Eca.Abstractions` and `Scfd.Collection.Abstractions`; every SCFD-side project gets
  the `WoD.Sdk.Beta.Be.Eca` `ContentSourceCategories` and `ContentPublishers` namespaces and the `Scfd.Collection` `Readers`, `Fetching`,
  `Challenges` and `Rendering` namespaces as global usings (`B/Directory.Build.props`), so SCFD code reads the types unqualified.
- [SourceCollection.Abstractions](../codebase/scfd.backend-services/packages/SourceCollection.Abstractions/README.md)
  owns `ContentPublisherDto`, `ContentSourceModel`, source status and policies. `Scfd.Abstractions` references it
  and retains the host's `ContentSourceRegistration`. Public namespaces are unchanged.
- [SourceCollection.Aggregates](../codebase/scfd.backend-services/packages/SourceCollection.Aggregates/README.md)
  keeps the source and its optional settings together with the publisher and category entities.

## Collection family

`WoD.Sdk.Beta.Be.Scfd.Collection.*` is the Collection family, listed after Sources: the run-stage seams, and the edge that fetches
and collects, on the namespace root `WoD.Sdk.Beta.Be.Scfd.Collection` (the contract and the edge share it). Its tests are
`B/tests/Scfd.Collection.Tests.Unit` and `B/tests/Scfd.Collection.Tests.Architecture`.

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions` | `sources/Collection.Abstractions` | contract | Eca.Abstractions, the kernel `WoD.Sdk.Beta.Be.Abstractions` | `Collection` (`ISourceCollectionBroker`, `ISourceCollectionBroker<TRequest>`, `SourceGetAllRequest<TExternal, TInternal>`, `SourceCollectionItem<TExternal, TInternal>`, `SourceFailure`) · `Readers` (captures, `ICaptureReader`, link observations, `SourceLabels`, `SourceCurrencies`, `SourceJson`, `SourceNumbers`) · `Fetching` (`IPageFetcher`, transports, `FetchOutcomeType`, `FetchResourceUsage`, `RobotsPolicyType`) · `Challenges` · `Rendering` (`IBrowserRenderer`, `RenderNeedType`) |
| `WoD.Sdk.Beta.Be.Scfd.Collection` | `sources/Collection` | edge | Eca.Abstractions, Scfd.Collection.Abstractions, core `WoD.Sdk.Beta.Be` and its staged pieces in `to-extract/be`, the ASP.NET shared framework | `Collection` (static and browser-rendered collection brokers, page collectors) · `Fetching` (direct, paced, robots-aware fetching with decoding and metering, an in-memory host repository) · `Pipelines` (collection pipelines and checkpoints) · `Rendering` (the fetch host gate) · `AddSourceCollection` |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Testing` | `sources/Collection.Testing` | test kit | Scfd.Collection.Abstractions, Eca.Abstractions, `WoD.Sdk.Beta.Be.Testing` | `FakePageFetcher`, `FakeBrowserRenderer`, `SourceCollectionBrokerConformance` (the suite every collection broker passes) |

- Its seams (`ISourceCollectionBroker`, the readers, fetching, challenges, rendering) moved from `Eca.Abstractions` to
  `Scfd.Collection.Abstractions` (2026-12-10); the reading-delay constants moved to `ReadingPaceConstants` in `Scfd.Collection.Abstractions`, and the retention class to `RegistrationConstants`.
- must reference only `Eca.*`, `Scfd.Collection.*`, the kernel, core and the ASP.NET framework, never a `Scfd.*` engine package.
- must name a category by its enum member: a registry's request (`SourceGetAllRequest<TExternal, TInternal>`) and item
  (`SourceCollectionItem<TExternal, TInternal>`) carry the members, never a string or a ref, and a broker resolves them
  through `SourceCollectionBroker.CategoryRoutes<TExternal, TInternal>(request)` (an external through `EnumRetirements.CurrentOf`, so a retired one reads its live
  successors; an internal through `EnumRouteMap.RoutesOf`). A stored value becomes a member once, at the store's edge, from its
  snake_case name (`SnakeCaseEnum`); a JSON value from its member name (`JsonStringEnumConverter<T>`). Developer, 2026-12-13:
  the enum member is the in-code reference to a category.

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
- must keep `Eca.Abstractions` within the dependencies in its row. `ContentPublisherSpec.Logo` uses Files'
  `FileContentSpec`, publisher keys use OMD's `OrganizationKey` and source platforms use `PlatformInstanceType`.
  The contract has no dependency on Collection or a store.
- must keep `Scfd.Collection.Abstractions` to `Eca.Abstractions` and the kernel: no framework reference, third-party package
  or SCFD project.
- must keep source collection entities, entity validators and repository interfaces in `Scfd.SourceCollection.Aggregates`.
  Keep implementations, the draft range validator, EF mappings, migrations, registration and sync in `Scfd.Module`.
- must keep a static broker free of `IBrowserRenderer`; only a `BrowserRendered` broker takes it.
- must give no `InternalsVisibleTo` from an `Eca.*` project to anything but `Eca.Tests.*`, nor from a `Scfd.Sources.Olx` or `Scfd.Collection[.*]` project to anything but `Scfd.Collection.Tests.*`.
- must release `Scfd.Sources.Olx`, `Scfd.Collection[.*]` and `Scfd.Delivery.*` on SCFD's `be-v*` line beside `Scfd.*`: one repository, one version line.

## Enforcement

| Check | Where | Catches |
|---|---|---|
| MSBuild error before references resolve | `B/Directory.Build.targets`, ECA's rules in `B/to-extract/eca/Directory.Build.targets` | Invalid contract dependencies (`CheckEcaContractReferences`, `CheckCollectionContractReferences`), forbidden ECA dependencies (`CheckEcaIsolation`) or a foreign `InternalsVisibleTo` |
| `EcaSeparationTests` | `B/to-extract/eca/tests/Eca.Tests.Architecture` | References from ECA to SCFD, forbidden contract or test kit dependencies, a public type outside the namespace root or a foreign friend assembly |
| `CheckDeliveryFamilySeparation` | `B/Directory.Build.targets` | a `Scfd.Delivery.*` project or package reference on an SCFD engine project or package (the earlier families and its own are allowed); a foreign `InternalsVisibleTo`. The Collection check refuses the reverse |
| `CollectionDependencyTests` | `B/tests/Scfd.Collection.Tests.Architecture` | a Collection assembly reference beyond `Eca.*`, `Scfd.Collection.*`, the kernel, core and the ASP.NET framework (any `Scfd.*` engine package); a Collection contract reference beyond `Eca.Abstractions`, the kernel and the runtime; the Collection family or the OLX source referencing an SCFD engine assembly or opening internals beyond `Scfd.Collection.Tests.*` |
| `EntityNamingTests`, `MappedEntityNamingTests` | `B/tests/Scfd.Tests.Architecture` | Entity naming in the Module and `Scfd.SourceCollection.Aggregates` assemblies and in the EF model |
| `verify-release-packages.sh` | `engineering/scripts/` | A packed package depending on a `.ToExtract` package, or a source, Collection or Delivery package exceeding its allowed dependencies |

## Architecture tests

- `EcaSeparationTests`: the type rules are NetArchTest; the assembly-reference and `InternalsVisibleTo` rules stay in
  reflection, which NetArchTest cannot express. It checks the ECA contract, domain and test kit assemblies, which
  `EcaAssemblies` names by type, so a new library is added there.
- The ECA contract has no SCFD, Collection or social media dependency. The Module architecture tests cover the store.
- `Scfd.Collection.*` and the OLX source are SCFD's: the ECA tier references neither; their rules (no SCFD engine
  reference, internals open to the Collection tests only) are in `Scfd.Collection.Tests.Architecture`.
- `CollectionDependencyTests` is a reflection rule because it reads assembly references, which a type-level NetArchTest
  rule cannot see; the Collection assembly references the `Eca.*` and `Scfd.Collection.*` families, the kernel and core,
  the ASP.NET framework and the runtime, and nothing else; the Collection contract assembly references `Eca.Abstractions`,
  the kernel and the runtime, and nothing else.
- `EnumNamingTests` (ECA and SCFD tiers) and `CollectionEnumNamingTests`: the SCFD tier reads every project in `packages`,
  `sources`, `delivery` and `service`; the ECA tier the contract and domain `EcaAssemblies` names; the Collection tier the
  `WoD.Sdk.Beta.Be.Scfd*` assemblies in its output folder (naming convention § Classification names).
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

- `B/Directory.Build.props` excludes `.ToExtract` projects from packaging. ECA is consumed by project reference.
- `engineering/scripts/packable-projects.sh` lists the release projects. OLX, Collection and Delivery publish on
  SCFD's `be-v*` line. Other adapters stay in the image.
- The package workflow runs the ECA and Collection unit and architecture tiers. Publishing is manual while paused.
