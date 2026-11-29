# Sources family

*Last updated: 2026-11-29*

`WoW2.Sdk.Beta.Be.Sources.*` is the registry-neutral package family: the seams and captures a registry reader needs,
with no SCFD store, run, post or delivery type. A product injects one registry (OLX) without SCFD; SCFD
(`WoW2.Sdk.Beta.Be.Harvest.*`) builds on the family one way, never back. Developer, 2026-11-29: "split now so that
we'll have strict separation".

Code: `B/sources/Abstractions` (`WoW.Two.Sdk.Beta.Be.Sources.Abstractions`, namespace root
`WoW.Two.Sdk.Beta.Be.Sources`), its tests in `B/tests/Sources.Tests.Unit`; `B` =
`engineering/codebase/harvest.backend-services`.

## Packages

| Package | Folder | Layer | References | Holds |
|---|---|---|---|---|
| `WoW2.Sdk.Beta.Be.Sources.Abstractions` | `sources/Abstractions` | contract | the kernel `WoW2.Sdk.Beta.Be.Abstractions` | `Readers` (captures, `ICaptureReader`, link observations) · `Fetching` (`IPageFetcher`, transports, `FetchOutcome`, `FetchUsage`, `RobotsPolicy`) · `Challenges` · `Rendering` (`IBrowserRenderer`, `RenderNeed`) · `Categories` |

- Planned, each in `sources/{Name}`: `Sources.Collection` (fetching, brokers, pipelines), `Sources.Playwright`,
  `Sources.Testing`, one `Sources.{Registry}` per registry.
- `Harvest.Abstractions` references `Sources.Abstractions`; every Harvest-side project gets the five Sources
  namespaces as global usings (`B/Directory.Build.props`), so SCFD code reads the moved types unqualified.

## Layer rules

- must not reference any `Harvest.*`, `HarvestAdapters.*` or `SCFD.*` project, or any `WoW2.Sdk.Beta.Be.Harvest.*`
  package, from a `Sources.*` project or a `Sources.Tests.*` tier.
- must keep `Sources.Abstractions` to the kernel: no framework reference beyond the runtime, no third-party package,
  no DI or options.
- must keep a static broker free of `IBrowserRenderer`; only a `BrowserRendered` broker takes it.
- must give no `InternalsVisibleTo` from a `Sources.*` project to anything but `Sources.Tests.*`.
- must release `Sources.*` on harvest's `be-v*` line beside `Harvest.*`: one repository, one version line.

## Enforcement

| Check | Where | Catches |
|---|---|---|
| MSBuild error before references resolve | `B/Directory.Build.targets` | a forbidden project or package reference; a contract package, project or framework reference; a foreign `InternalsVisibleTo` |
| `SourcesSeparationTests` | `B/tests/Sources.Tests.Unit` (`--filter FullyQualifiedName~SourcesSeparation`) | a built `Sources.*` assembly that references SCFD, a contract reference beyond the kernel, a public type outside the namespace root, a foreign friend assembly |
| `verify-release-packages.sh` | `engineering/scripts/` | a `Sources.*` nuspec on a `Harvest.*` package; the Sources contract on more than the kernel |

## Release

- `B/Directory.Build.props` packs `sources/` projects named `WoW.Two.Sdk.Beta.Be.Sources.*`; the other `sources/`
  projects (the `HarvestAdapters.*` readers, until they split) stay image-only.
- `engineering/scripts/packable-projects.sh` prints the packable set; `publish-packages.yml` packs it, runs
  `Sources.Tests.Unit` in the package gate and releases on a change under `sources/`.
- A new `Sources.*` package id needs nuget.org to accept it under the existing trusted-publishing policy on its first
  push; unverified until the first release.
