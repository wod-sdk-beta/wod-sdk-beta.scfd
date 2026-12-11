# Sources family

*Last updated: 2026-12-10*

`WoW2.Sdk.Beta.Be.Scfd.Sources.*` is the registry-neutral base package family: the publishers, sources and categories a registry
declares, with no collection seam and no SCFD store, run, post or delivery type. A product injects one registry (OLX) without SCFD; SCFD
(`WoW2.Sdk.Beta.Be.Scfd.*`) builds on the family one way, never back. Developer, 2026-11-29: "split now so that
we'll have strict separation".

Code: `B/sources/Abstractions` (`WoW.Two.Sdk.Beta.Be.Scfd.Sources.Abstractions`) and `B/sources/Aggregates`
(`WoW.Two.Sdk.Beta.Be.Scfd.Sources.Aggregates`), both on the namespace root `WoW.Two.Sdk.Beta.Be.Scfd.Sources`, their tests
in `B/tests/Scfd.Sources.Tests.Unit` and `B/tests/Scfd.Sources.Tests.Architecture`; `B` =
`engineering/codebase/scfd.backend-services`. The family order is Sources, Collection, Delivery: `Scfd.Collection` is its own
family after Sources, and `Scfd.Delivery`, the feed-delivery and querying side, comes after both (below). A family references
only the families before it and the SDK.
Developer, 2026-12-10: the run-stage seams move out of Sources into `Scfd.Collection.Abstractions` ("confirmed let's move now, we'll
refine later"); types and members are unchanged, and the namespaces `Scfd.Sources.{Challenges,Collection,Fetching,Readers,Rendering}`
became `Scfd.Collection.{same}`.

## Packages

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions` | `sources/Abstractions` | contract | the kernel `WoW2.Sdk.Beta.Be.Abstractions`, `WoW2.Sdk.Beta.Be.Files.Abstractions` and `WoW2.Sdk.Beta.Be.SocialMedia.Abstractions` (the post source type and read method) | `PostPublishers` (`Models/PostPublisherSpec`, `PostPublisherConstants`) · `PostSources` (`Models/PostSourceSpec`, `PostSourceSpecConstants`, family and posture vocabularies) · `Categories`; no collection, reader, fetching, challenge or rendering seam |
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Aggregates` | `sources/Aggregates` | aggregates | Scfd.Sources.Abstractions, the kernel `WoW2.Sdk.Beta.Be.Abstractions`, `WoW2.Sdk.Beta.Be.Data.Abstractions` | `PostPublishers.Entities` (`PostPublisherEntity`; `Scfd.Module` maps it to `scfd.post_publishers`). Entities with their repositories and validators; no repository or validator yet |
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Validation` | `sources/Validation` | edge | Scfd.Sources.Abstractions, `WoW2.Sdk.Beta.Be.SocialMedia.Validation` (a platform's own address), `WoW2.Sdk.Beta.Be.Validation.Formats` (the trimmed-text and address-form rules), core `WoW2.Sdk.Beta.Be`, ASP.NET shared framework | `PostPublisherSpecValidator` exposes `IValidator<PostPublisherSpec>` through its default SDK adapter |
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Olx` | `sources/Olx` | edge | Scfd.Sources.Abstractions, Scfd.Collection.Abstractions, Scfd.Collection, AngleSharp | OLX Uzbekistan: `OlxSourceCollectionBroker` with `OlxGetAllRequest`, `OlxCaptureReader`, `OlxUrls.IsHost`, `OlxSourceFields`, `OlxCategories` |

- Planned, each in `sources/{Name}`: `Scfd.Sources.Playwright`, one `Scfd.Sources.{Registry}` per registry still inside its
  `ScfdAdapters.*` project.
- `Scfd.Module`, `Scfd.Sources.Olx` and `ScfdAdapters.Integrations` reference `Scfd.Collection`.
- `Scfd.Module` references `Scfd.Sources.Aggregates` and holds the entities' EF mapping and migrations.
  Its `PostgresPostPublisherRepository` owns publisher storage.
- `Scfd.Module` and `Scfd.Testing` share the publisher rules from `Scfd.Sources.Validation`. Registry consumers can
  take that package when they need to validate declarations independently.
- `Scfd.Abstractions` references `Scfd.Sources.Abstractions` and `Scfd.Collection.Abstractions`; every SCFD-side project gets
  the `Scfd.Sources` `PostSourceCategories` and `PostPublishers` namespaces and the `Scfd.Collection` `Readers`, `Fetching`,
  `Challenges` and `Rendering` namespaces as global usings (`B/Directory.Build.props`), so SCFD code reads the types unqualified.
- `PostPublisherModel` is not in the family: it lives in `Scfd.Abstractions`
  (`WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers`) until a later layering analysis (developer, 2026-12-06).
- `Scfd.Abstractions` owns `PostSourceRegistration` and `PostSourceModel` for hosts. `Scfd.Module` owns
  `PostSourceEntity` and its repository because the source row carries SCFD's catalog, retention and processing state.

## Collection family

`WoW2.Sdk.Beta.Be.Scfd.Collection.*` is the Collection family, listed after Sources: the run-stage seams, and the edge that fetches
and collects, on the namespace root `WoW.Two.Sdk.Beta.Be.Scfd.Collection` (the contract and the edge share it). Its tests are
`B/tests/Scfd.Collection.Tests.Unit` and `B/tests/Scfd.Collection.Tests.Architecture`.

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoW2.Sdk.Beta.Be.Scfd.Collection.Abstractions` | `sources/Collection.Abstractions` | contract | Scfd.Sources.Abstractions, the kernel `WoW2.Sdk.Beta.Be.Abstractions` | `Collection` (`ISourceCollectionBroker`, `ISourceCollectionBroker<TRequest>`, `SourceFailure`) · `Readers` (captures, `ICaptureReader`, link observations, `SourceLabels`, `SourceCurrencies`) · `Fetching` (`IPageFetcher`, transports, `FetchOutcomeType`, `FetchResourceUsage`, `RobotsPolicyType`) · `Challenges` · `Rendering` (`IBrowserRenderer`, `RenderNeedType`) |
| `WoW2.Sdk.Beta.Be.Scfd.Collection` | `sources/Collection` | edge | Scfd.Sources.Abstractions, Scfd.Collection.Abstractions, core `WoW2.Sdk.Beta.Be`, the ASP.NET shared framework | `Collection` (static and browser-rendered collection brokers, page collectors) · `Fetching` (direct, paced, robots-aware fetching with decoding and metering, an in-memory host repository) · `Pipelines` (collection pipelines and checkpoints) · `Rendering` (the fetch host gate) · `AddSourceCollection` |
| `WoW2.Sdk.Beta.Be.Scfd.Collection.Testing` | `sources/Collection.Testing` | test kit | Scfd.Collection.Abstractions, Scfd.Sources.Abstractions, `WoW2.Sdk.Beta.Be.Testing` | `FakePageFetcher`, `FakeBrowserRenderer`, `SourceCollectionBrokerConformance` (the suite every collection broker passes) |

- Its seams (`ISourceCollectionBroker`, the readers, fetching, challenges, rendering) moved from `Scfd.Sources.Abstractions` to
  `Scfd.Collection.Abstractions` (2026-12-10); the reading-delay constants moved to `ReadingPaceConstants` in `Scfd.Collection.Abstractions`, and the retention class to `RegistrationConstants`.
- must reference only `Scfd.Sources.*`, `Scfd.Collection.*`, the kernel, core and the ASP.NET framework, never a `Scfd.*` engine package.

## Delivery family

`WoW2.Sdk.Beta.Be.Scfd.Delivery.Abstractions` opens the Delivery family, listed after Sources and Collection: the feed-delivery
and querying side. Packages are `WoW2.Sdk.Beta.Be.Scfd.Delivery.{Layer}` on the namespace root
`WoW.Two.Sdk.Beta.Be.Scfd.Delivery`, in `B/delivery/{Layer}`. Its tests will be `Scfd.Delivery.Tests.{Tier}`.
Developer, 2026-12-09: sources must not define how much a query returns; querying is delivery logic.

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoW2.Sdk.Beta.Be.Scfd.Delivery.Abstractions` | `delivery/Abstractions` | contract | nothing yet; at most the kernel `WoW2.Sdk.Beta.Be.Abstractions` and `Scfd.Sources.Abstractions` | `Posts.Constants` (`PostQueryConstants`: `DefaultPostsLimit`, `MaxPostsLimit`, `OverviewDays`) |

- `Scfd.Abstractions` references `Scfd.Delivery.Abstractions`: its post source overview contract defaults a query's limit to
  `PostQueryConstants.DefaultPostsLimit`, and `Scfd.Module`, `Scfd.Client`, `Scfd.Hosting` and `Scfd.Testing` read the limits through it.
- The delivery types already in `Scfd.Abstractions` (`WoW.Two.Sdk.Beta.Be.Scfd.Delivery`) share the namespace root and
  stay there until a later split of the family.
- must reference only the SDK, `Scfd.Sources.*`, `Scfd.Collection` and `Scfd.Delivery.*`, never an SCFD engine package.

## Layer rules

- must not reference any `Scfd.*`, `ScfdAdapters.*` or `SCFD.*` project, or any `WoW2.Sdk.Beta.Be.Scfd.*`
  package, from a `Scfd.Sources.*` or `Scfd.Collection.*` project (`Scfd.Collection` included) or a `Scfd.Sources.Tests.*` or `Scfd.Collection.Tests.*` tier;
  the `Scfd.Sources.*` and `Scfd.Collection[.*]` names are the families', not the engine's. `Scfd.Delivery.*` is after them, so
  to them it is an engine package.
- must reference, from a `Scfd.Delivery.*` project or a `Scfd.Delivery.Tests.*` tier, only the SDK, `Scfd.Sources.*`,
  `Scfd.Collection[.*]` and `Scfd.Delivery.*`: no other `Scfd.*`, `ScfdAdapters.*` or `SCFD.*` project and no other
  `WoW2.Sdk.Beta.Be.Scfd.*` package.
- must give no `InternalsVisibleTo` from a `Scfd.Delivery.*` project to anything but `Scfd.Delivery.Tests.*`.
- must keep `Scfd.Sources.Abstractions` to the kernel, Files abstractions and the social media abstractions (the post source type and read method). `PostPublisherSpec.Logo` uses the Files
  package's `FileContentSpec`. The runtime supplies framework types. It references no `Scfd.Collection.*` project or package: the
  base layer knows nothing of collection.
- must keep `Scfd.Collection.Abstractions` to `Scfd.Sources.Abstractions` and the kernel: no framework reference, third-party package
  or SCFD project.
- must keep `Scfd.Sources.Aggregates` to `Scfd.Sources.Abstractions`, the kernel and `WoW2.Sdk.Beta.Be.Data.Abstractions`: no
  framework reference beyond the runtime, no third-party package, no ORM.
- must point `Scfd.Sources.Aggregates` and `Scfd.Sources.Validation` at `Scfd.Sources.Abstractions`. Consumers can take
  the specification contract, opt into the validator or choose the publisher entity according to their needs.
- must keep the entities' EF mapping and migrations in `Scfd.Module`.
- must keep a static broker free of `IBrowserRenderer`; only a `BrowserRendered` broker takes it.
- must give no `InternalsVisibleTo` from a `Scfd.Sources.*` or `Scfd.Collection[.*]` project to anything but `Scfd.Sources.Tests.*` and `Scfd.Collection.Tests.*`.
- must release `Scfd.Sources.*`, `Scfd.Collection[.*]` and `Scfd.Delivery.*` on SCFD's `be-v*` line beside `Scfd.*`: one repository, one version line.

## Enforcement

| Check | Where | Catches |
|---|---|---|
| MSBuild error before references resolve | `B/Directory.Build.targets` | a forbidden project or package reference; a Sources or Collection contract, or aggregates, package, project or framework reference beyond its row (`CheckSourcesContractReferences`, `CheckCollectionContractReferences`); a foreign `InternalsVisibleTo` |
| `SourcesSeparationTests` | `B/tests/Scfd.Sources.Tests.Architecture` (`--filter FullyQualifiedName~SourcesSeparation`; NetArchTest type rules, reflection for references and friend assemblies) | a built `Scfd.Sources.*` assembly that references SCFD, a contract or aggregates reference beyond its row, the Sources contract referencing or using any `Scfd.Collection.*` assembly (`Contract_ShouldReferenceNoCollectionAssembly`, `Contract_ShouldNotUseAnyCollectionType`), a public type outside the namespace root, a foreign friend assembly |
| `CheckDeliveryFamilySeparation` | `B/Directory.Build.targets` | a `Scfd.Delivery.*` project or package reference on an SCFD engine project or package (the earlier families and its own are allowed); a foreign `InternalsVisibleTo`. The Sources and Collection check refuses the reverse |
| `CollectionDependencyTests` | `B/tests/Scfd.Collection.Tests.Architecture` | a Collection assembly reference beyond `Scfd.Sources.*`, `Scfd.Collection.*`, the kernel, core and the ASP.NET framework (any `Scfd.*` engine package); a Collection contract reference beyond `Scfd.Sources.Abstractions`, the kernel and the runtime |
| `EntityNamingTests` | `B/tests/Scfd.Sources.Tests.Architecture` | a Sources aggregates entity not named `*Entity`, singular |
| `verify-release-packages.sh` | `engineering/scripts/` | a `Scfd.Sources.*` or `Scfd.Collection[.*]` nuspec on a `Scfd.*` engine package (`Scfd.Delivery` included); a `Scfd.Delivery.*` nuspec on an engine package; the Sources contract or aggregates, the Collection contract, or the Delivery contract, on more than its row |

## Architecture tests

- `SourcesSeparationTests`: the type rules are NetArchTest; the assembly-reference and `InternalsVisibleTo` rules stay in
  reflection, which NetArchTest cannot express. It checks every `WoW.Two.Sdk.Beta.Be.Scfd.Sources.*` assembly the tier
  references, so a new library joins by reference.
- Layer rules: no Sources assembly references SCFD; the contract takes the kernel and Files abstractions and no Collection
  assembly; the aggregates take the Sources contract, the kernel and the be data abstractions; internals open to the Sources and
  Collection tests.
- `Scfd.Collection.*` is the Collection family's: allowed as a reference (the OLX source builds on it); its own rules are in
  `Scfd.Collection.Tests.Architecture`.
- `CollectionDependencyTests` is a reflection rule because it reads assembly references, which a type-level NetArchTest
  rule cannot see; the Collection assembly references the `Scfd.Sources.*` and `Scfd.Collection.*` families, the kernel and core,
  the ASP.NET framework and the runtime, and nothing else; the Collection contract assembly references `Scfd.Sources.Abstractions`,
  the kernel and the runtime, and nothing else.
- `EnumNamingTests` (Sources, Collection and SCFD tiers): the checked assemblies are the `WoW.Two.Sdk.Beta.Be.Scfd*`
  ones in the tier's output folder, so a project the tier references joins by reference; the SCFD tier's list is the
  production assemblies, the Sources tier's the Sources family and `Scfd.Collection[.*]`, the Collection tier's
  `Scfd.Collection[.*]` and the Sources family it references (naming convention § Classification names).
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
- `OlxCategoriesTests`: the validator checks the attributes on the enum members, so `OlxCategories.Current` trusts them;
  the tests pin what the lookups give on it.
- `PostSourceCategoryRegistryTests` use a small OLX-shaped pair of enums: routes, the deepest route match, the host check, the
  tree, what a parent covers and the internal leaf of an external category; then each declaration-shape error the
  constructor throws. `PostSourceCategoryRegistryValidatorTests` pin the eight rules, a valid registry first, then one broken
  declaration per rule.

## Release

- `B/Directory.Build.props` packs `delivery/` projects named `WoW.Two.Sdk.Beta.Be.Scfd.Delivery.*` and `sources/` projects named `WoW.Two.Sdk.Beta.Be.Scfd.Sources.*` and `WoW.Two.Sdk.Beta.Be.Scfd.Collection[.*]`; the other `sources/`
  projects stay image-only: the `ScfdAdapters.*` readers not yet split, and the OLX adapter in `sources/OlxAdapter`.
- `engineering/scripts/packable-projects.sh` prints the packable set; `publish-packages.yml` packs it, runs
  the `Scfd.Sources` and `Scfd.Collection` unit and architecture tiers in the package gate and, while publishing is paused (manual dispatch only), releases nothing on a change under `sources/` or `delivery/`.
- A new `Scfd.Sources.*`, `Scfd.Collection[.*]` or `Scfd.Delivery.*` package id needs nuget.org to accept it under the existing trusted-publishing policy on its first
  push; unverified until the first release.
