# Sources family

*Last updated: 2026-12-07*

`WoW2.Sdk.Beta.Be.Scfd.Sources.*` is the registry-neutral package family: the seams and captures a registry reader needs,
with no SCFD store, run, post or delivery type. A product injects one registry (OLX) without SCFD; SCFD
(`WoW2.Sdk.Beta.Be.Scfd.*`) builds on the family one way, never back. Developer, 2026-11-29: "split now so that
we'll have strict separation".

Code: `B/sources/Abstractions` (`WoW.Two.Sdk.Beta.Be.Scfd.Sources.Abstractions`) and `B/sources/Aggregates`
(`WoW.Two.Sdk.Beta.Be.Scfd.Sources.Aggregates`), both on the namespace root `WoW.Two.Sdk.Beta.Be.Scfd.Sources`, their tests
in `B/tests/Scfd.Sources.Tests.Unit` and `B/tests/Scfd.Sources.Tests.Architecture`; `B` =
`engineering/codebase/scfd.backend-services`. The Collection family, `Scfd.Collection`, is its own family after Sources (below).

## Packages

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions` | `sources/Abstractions` | contract | the kernel `WoW2.Sdk.Beta.Be.Abstractions` and `WoW2.Sdk.Beta.Be.Files.Abstractions` | `PostPublishers` (`Models/PostPublisherSpec`, `PostPublisherConstants`) · `PostSources` (`Models/PostSourceSpec`, `PostSourceSpecConstants`, family and posture vocabularies) · `Collection` (`ISourceCollectionBroker`, `ISourceCollectionBroker<TRequest>`, `SourceFailure`) · `Readers` (captures, `ICaptureReader`, link observations, `SourceLabels`, `SourceCurrencies`) · `Fetching` (`IPageFetcher`, transports, `FetchOutcomeType`, `FetchResourceUsage`, `RobotsPolicyType`) · `Challenges` · `Rendering` (`IBrowserRenderer`, `RenderNeedType`) · `Categories` |
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Aggregates` | `sources/Aggregates` | aggregates | Scfd.Sources.Abstractions, the kernel `WoW2.Sdk.Beta.Be.Abstractions`, `WoW2.Sdk.Beta.Be.Data.Abstractions` | `PostPublishers.Entities` (`PostPublisherEntity`; `Scfd.Module` maps it to `scfd.post_publishers`). Entities with their repositories and validators; no repository or validator yet |
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Validation` | `sources/Validation` | edge | Scfd.Sources.Abstractions, core `WoW2.Sdk.Beta.Be`, ASP.NET shared framework | `PostPublisherSpecValidator` exposes `IValidator<PostPublisherSpec>` through its default SDK adapter |
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Testing` | `sources/Testing` | test kit | Scfd.Sources.Abstractions, `WoW2.Sdk.Beta.Be.Testing` | `FakePageFetcher`, `FakeBrowserRenderer`, `SourceCollectionBrokerConformance` (the suite every collection broker passes) |
| `WoW2.Sdk.Beta.Be.Scfd.Sources.Olx` | `sources/Olx` | edge | Scfd.Sources.Abstractions, Scfd.Collection, AngleSharp | OLX Uzbekistan: `OlxSourceCollectionBroker` with `OlxGetAllRequest`, `OlxCaptureReader`, `OlxUrls.IsHost`, `OlxSourceFields`, `OlxCategoryTrees` |

- Planned, each in `sources/{Name}`: `Scfd.Sources.Playwright`, one `Scfd.Sources.{Registry}` per registry still inside its
  `ScfdAdapters.*` project.
- `Scfd.Module`, `Scfd.Sources.Olx` and `ScfdAdapters.Integrations` reference `Scfd.Collection`.
- `Scfd.Module` references `Scfd.Sources.Aggregates` and holds the entities' EF mapping and migrations.
  Its `PostgresPostPublisherRepository` owns publisher storage.
- `Scfd.Module` and `Scfd.Testing` share the publisher rules from `Scfd.Sources.Validation`. Registry consumers can
  take that package when they need to validate declarations independently.
- `Scfd.Abstractions` references `Scfd.Sources.Abstractions`; every SCFD-side project gets the six Sources
  contract namespaces as global usings (`B/Directory.Build.props`), so SCFD code reads the moved types unqualified.
- `PostPublisherModel` is not in the family: it lives in `Scfd.Abstractions`
  (`WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers`) until a later layering analysis (developer, 2026-12-06).
- `Scfd.Abstractions` owns `PostSourceRegistration` and `PostSourceModel` for hosts. `Scfd.Module` owns
  `PostSourceEntity` and its repository because the source row carries SCFD's catalog, retention and processing state.

## Collection family

`WoW2.Sdk.Beta.Be.Scfd.Collection` is the first package of the Collection family, listed after Sources: the edge that fetches
and collects, on the namespace root `WoW.Two.Sdk.Beta.Be.Scfd.Collection`. Its tests are `B/tests/Scfd.Collection.Tests.Unit`
and `B/tests/Scfd.Collection.Tests.Architecture`.

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoW2.Sdk.Beta.Be.Scfd.Collection` | `sources/Collection` | edge | Scfd.Sources.Abstractions, core `WoW2.Sdk.Beta.Be`, the ASP.NET shared framework | `Collection` (static and browser-rendered collection brokers, page collectors) · `Fetching` (direct, paced, robots-aware fetching with decoding and metering, an in-memory host repository) · `Pipelines` (collection pipelines and checkpoints) · `Rendering` (the fetch host gate) · `AddSourceCollection` |

- Its seams (`ISourceCollectionBroker`, the readers, fetching, rendering) stay in `Scfd.Sources.Abstractions` for now and move in the sources phase.
- must reference only `Scfd.Sources.*`, the kernel, core and the ASP.NET framework, never a `Scfd.*` engine package.

## Layer rules

- must not reference any `Scfd.*`, `ScfdAdapters.*` or `SCFD.*` project, or any `WoW2.Sdk.Beta.Be.Scfd.*`
  package, from a `Scfd.Sources.*` or `Scfd.Collection` project or a `Scfd.Sources.Tests.*` or `Scfd.Collection.Tests.*` tier;
  the `Scfd.Sources.*` and `Scfd.Collection` names are the families', not the engine's.
- must keep `Scfd.Sources.Abstractions` to the kernel and Files abstractions. `PostPublisherSpec.Logo` uses the Files
  package's `FileContentSpec`. The runtime supplies framework types.
- must keep `Scfd.Sources.Aggregates` to `Scfd.Sources.Abstractions`, the kernel and `WoW2.Sdk.Beta.Be.Data.Abstractions`: no
  framework reference beyond the runtime, no third-party package, no ORM.
- must point `Scfd.Sources.Aggregates` and `Scfd.Sources.Validation` at `Scfd.Sources.Abstractions`. Consumers can take
  the specification contract, opt into the validator or choose the publisher entity according to their needs.
- must keep the entities' EF mapping and migrations in `Scfd.Module`.
- must keep a static broker free of `IBrowserRenderer`; only a `BrowserRendered` broker takes it.
- must give no `InternalsVisibleTo` from a `Scfd.Sources.*` or `Scfd.Collection` project to anything but `Scfd.Sources.Tests.*` and `Scfd.Collection.Tests.*`.
- must release `Scfd.Sources.*` and `Scfd.Collection` on SCFD's `be-v*` line beside `Scfd.*`: one repository, one version line.

## Enforcement

| Check | Where | Catches |
|---|---|---|
| MSBuild error before references resolve | `B/Directory.Build.targets` | a forbidden project or package reference; a contract or aggregates package, project or framework reference beyond its row; a foreign `InternalsVisibleTo` |
| `SourcesSeparationTests` | `B/tests/Scfd.Sources.Tests.Architecture` (`--filter FullyQualifiedName~SourcesSeparation`; NetArchTest type rules, reflection for references and friend assemblies) | a built `Scfd.Sources.*` assembly that references SCFD, a contract or aggregates reference beyond its row, a public type outside the namespace root, a foreign friend assembly |
| `CollectionDependencyTests` | `B/tests/Scfd.Collection.Tests.Architecture` | a Collection assembly reference beyond `Scfd.Sources.*`, the kernel, core and the ASP.NET framework (any `Scfd.*` engine package) |
| `EntityNamingTests` | `B/tests/Scfd.Sources.Tests.Architecture` | a Sources aggregates entity not named `*Entity`, singular |
| `verify-release-packages.sh` | `engineering/scripts/` | a `Scfd.Sources.*` or `Scfd.Collection` nuspec on a `Scfd.*` engine package; the Sources contract or aggregates on more than its row |

## Release

- `B/Directory.Build.props` packs `sources/` projects named `WoW.Two.Sdk.Beta.Be.Scfd.Sources.*` and `WoW.Two.Sdk.Beta.Be.Scfd.Collection`; the other `sources/`
  projects stay image-only: the `ScfdAdapters.*` readers not yet split, and the OLX adapter in `sources/OlxAdapter`.
- `engineering/scripts/packable-projects.sh` prints the packable set; `publish-packages.yml` packs it, runs
  the `Scfd.Sources` and `Scfd.Collection` unit and architecture tiers in the package gate and releases on a change under `sources/`.
- A new `Scfd.Sources.*` or `Scfd.Collection` package id needs nuget.org to accept it under the existing trusted-publishing policy on its first
  push; unverified until the first release.
