# Sources family

*Last updated: 2026-12-06*

`WoW2.Sdk.Beta.Be.Sources.*` is the registry-neutral package family: the seams and captures a registry reader needs,
with no SCFD store, run, post or delivery type. A product injects one registry (OLX) without SCFD; SCFD
(`WoW2.Sdk.Beta.Be.Scfd.*`) builds on the family one way, never back. Developer, 2026-11-29: "split now so that
we'll have strict separation".

Code: `B/sources/Abstractions` (`WoW.Two.Sdk.Beta.Be.Sources.Abstractions`) and `B/sources/Aggregates`
(`WoW.Two.Sdk.Beta.Be.Sources.Aggregates`), both on the namespace root `WoW.Two.Sdk.Beta.Be.Sources`, their tests
in `B/tests/Sources.Tests.Unit`; `B` =
`engineering/codebase/scfd.backend-services`.

## Packages

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoW2.Sdk.Beta.Be.Sources.Abstractions` | `sources/Abstractions` | contract | the kernel `WoW2.Sdk.Beta.Be.Abstractions` | `Common` (`KeyConstants`, the one key pattern) · `PostPublishers` (`Models/PostPublisherSpec`, `PostPublisherConstants`) · `Collection` (`ISourceCollectionBroker`; the typed `ISourceCollectionBroker<TRequest>` a product injects for one registry; `SourceFailure`, a failed read's group, outcome and evidence) · `Readers` (captures, `ICaptureReader`, link observations, `SourceLabels`, `SourceCurrencies`) · `Fetching` (`IPageFetcher`, transports, `FetchOutcome`, `FetchResourceUsage`, `RobotsPolicy`) · `Challenges` · `Rendering` (`IBrowserRenderer`, `RenderNeed`) · `Categories` |
| `WoW2.Sdk.Beta.Be.Sources.Aggregates` | `sources/Aggregates` | aggregates | Sources.Abstractions, the kernel `WoW2.Sdk.Beta.Be.Abstractions`, `WoW2.Sdk.Beta.Be.Data.Abstractions` | `PostPublishers.Entities` (`PostPublisherEntity`; `Scfd.Module` maps it to `scfd.post_publishers`). Entities with their repositories and validators; no repository or validator yet |
| `WoW2.Sdk.Beta.Be.Sources.Collection` | `sources/Collection` | edge | Sources.Abstractions, core `WoW2.Sdk.Beta.Be`, the ASP.NET shared framework | `Collection` (static and browser-rendered collection brokers, page collectors) · `Fetching` (direct, paced, robots-aware fetching with decoding and metering, an in-memory host repository) · `Pipelines` (collection pipelines and checkpoints) · `Rendering` (the fetch host gate) · `AddSourceCollection` |
| `WoW2.Sdk.Beta.Be.Sources.Testing` | `sources/Testing` | test kit | Sources.Abstractions, `WoW2.Sdk.Beta.Be.Testing` | `FakePageFetcher`, `FakeBrowserRenderer`, `SourceCollectionBrokerConformance` (the suite every collection broker passes) |
| `WoW2.Sdk.Beta.Be.Sources.Olx` | `sources/Olx` | edge | Sources.Abstractions, Sources.Collection, AngleSharp | OLX Uzbekistan: `OlxSourceCollectionBroker` with `OlxGetAllRequest`, `OlxCaptureReader`, `OlxUrls.IsHost`, `OlxSourceFields`, `OlxCategoryTrees` |

- Planned, each in `sources/{Name}`: `Sources.Playwright`, one `Sources.{Registry}` per registry still inside its
  `ScfdAdapters.*` project.
- `Scfd.Module`, `Sources.Olx` and `ScfdAdapters.Integrations` reference `Sources.Collection`.
- `Scfd.Module` references `Sources.Aggregates` and holds the entities' EF mapping and migrations.
- `Scfd.Abstractions` references `Sources.Abstractions`; every SCFD-side project gets the six Sources
  contract namespaces as global usings (`B/Directory.Build.props`), so SCFD code reads the moved types unqualified.
- `PostPublisherModel` is not in the family: it lives in `Scfd.Abstractions`
  (`WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers`) until a later layering analysis (developer, 2026-12-06).

## Layer rules

- must not reference any `Scfd.*`, `ScfdAdapters.*` or `SCFD.*` project, or any `WoW2.Sdk.Beta.Be.Scfd.*`
  package, from a `Sources.*` project or a `Sources.Tests.*` tier.
- must keep `Sources.Abstractions` to the kernel: no framework reference beyond the runtime, no third-party package,
  no DI or options.
- must keep `Sources.Aggregates` to `Sources.Abstractions`, the kernel and `WoW2.Sdk.Beta.Be.Data.Abstractions`: no
  framework reference beyond the runtime, no third-party package, no ORM.
- must point `Sources.Aggregates` at `Sources.Abstractions`, never the reverse, so a consumer that only declares or
  reads pulls no entity; such a consumer validates nothing.
- must keep the entities' EF mapping and migrations in `Scfd.Module`.
- must keep a static broker free of `IBrowserRenderer`; only a `BrowserRendered` broker takes it.
- must give no `InternalsVisibleTo` from a `Sources.*` project to anything but `Sources.Tests.*`.
- must release `Sources.*` on SCFD's `be-v*` line beside `Scfd.*`: one repository, one version line.

## Enforcement

| Check | Where | Catches |
|---|---|---|
| MSBuild error before references resolve | `B/Directory.Build.targets` | a forbidden project or package reference; a contract or aggregates package, project or framework reference beyond its row; a foreign `InternalsVisibleTo` |
| `SourcesSeparationTests` | `B/tests/Sources.Tests.Unit` (`--filter FullyQualifiedName~SourcesSeparation`) | a built `Sources.*` assembly that references SCFD, a contract or aggregates reference beyond its row, a public type outside the namespace root, a foreign friend assembly |
| `verify-release-packages.sh` | `engineering/scripts/` | a `Sources.*` nuspec on a `Scfd.*` package; the Sources contract or aggregates on more than its row |

## Release

- `B/Directory.Build.props` packs `sources/` projects named `WoW.Two.Sdk.Beta.Be.Sources.*`; the other `sources/`
  projects stay image-only: the `ScfdAdapters.*` readers not yet split, and the OLX adapter in `sources/OlxAdapter`.
- `engineering/scripts/packable-projects.sh` prints the packable set; `publish-packages.yml` packs it, runs
  `Sources.Tests.Unit` in the package gate and releases on a change under `sources/`.
- A new `Sources.*` package id needs nuget.org to accept it under the existing trusted-publishing policy on its first
  push; unverified until the first release.
