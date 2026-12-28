# scripts/

Release helpers `publish-packages.yml` calls, the repository checks, and `lanes.sh`, the local lanes' runner; each runs
from anywhere in the repository.

| Script | Does |
|---|---|
| `next-version.sh be\|fe` | prints the next version: `11.y.z-beta` from the newest `be-v*` tag; `0.0.z` from the higher of the newest `fe-v*` tag and npm |
| `test-next-version.sh` | tests the version logic in throwaway repositories (CI: the delivery workflow's release-scripts check) |
| `packable-projects.sh` | Lists the SCFD, Sources, Collection and Delivery release projects. Excludes `to-extract/`, `*.ToExtract.csproj` and explicit `IsPackable=false` projects. The pack loop, both verifiers and `package-registry.sh` use this list. |
| `verify-release-packages.sh <dir> <version> <commit>` | checks each project's nupkg and snupkg, metadata, README, assembly, `BackendSdkVersion` pin and shared release version. ECA must stay independent of SCFD, EF Core and the SDK data packages. The social media packages have additional dependency limits. |
| `test-verify-release-packages.sh` | tests version and dependency rules with throwaway packages, including rejection of persistence dependencies in ECA and acceptance in `Scfd.Module`; on a restored backend it also packs the release projects into a folder it removes and verifies them, listing each `.ToExtract` dependency that still stops a release |
| `verify-published-packages.sh <version> \| --list` | polls GitHub Packages (`gh api` versions of each id, `GH_TOKEN`, 300 s by default) until every id shows the version; `--list` prints the ids and calls nothing |
| `pack-smoke.sh <dir> <version>` | restores the exact SCFD version from local artifacts only in a throwaway consumer, supplies the host's Files brokers from the pinned Files test kit, resolves both forms and checks that `Scfd.Module` ships the content package sync entry point and summary |
| `check-links.sh [root]` | checks every relative link, its `#anchor` and every backticked path under a top folder in all `.md` files, `engineering/planning/` and `.claude/rules/` excepted; prints `file:line` per dead link (CI: `documents.yml`) |
| `test-check-links.sh` | tests each kind of dead link, and what is not one, on throwaway trees (CI: the release-scripts check) |
| `package-registry.sh [--write] [root]` | fails when the generated project list or a table of `architecture/package-registry.md` differs from the solution; `--write` rebuilds the list (CI: `documents.yml`) |
| [`brand/`](brand/brand.md) | SCFD's brand scripts: rebuild the SVG masters, export the product icons and rasters, verify both |
| `lanes.sh build\|up\|rebuild\|status\|down\|logs <lane>\|instagram <lane>` | the two local SCFD lanes (Ocharo 18451, Haven 18452) from one image, `scfd:master-local`, built from the working tree with the console built on the host: `rebuild` builds, recreates both lanes and prints each console's `version` and `sourceRevision`; `instagram` asks for a token, account ID and Graph version, writes the three `SCFD_INSTAGRAM_*` keys into the lane's `.env` (mode 600) and recreates that lane's `scfd` container (`deployment/local-lanes/local-lanes.md`) |
| `test-lanes-instagram.sh` | tests the `lanes.sh instagram` env file writer through its test seam (`LANES_ENV_DIR`, `LANES_NO_DOCKER=1`) in throwaway folders with fake values and no docker call: keys replaced in place, a repeat dropped, missing keys appended, mode 600; bad answers leave the file untouched (CI: the release-scripts check) |

## Releases

Package publishing is paused (developer, 2026-12-11): `publish-packages.yml` runs only by hand (`workflow_dispatch`); a push or tag publishes no package. The image still publishes.

| Artifact | Line | Tag | Workflow |
|---|---|---|---|
| NuGet family (GitHub Packages) | `11.y.z-beta` | `be-v{version}` | `publish-packages.yml`, jobs `be-build`, `be-release` |
| `@wod-sdk-beta/fe-scfd` (GitHub Packages) | `0.0.z` | `fe-v{version}` | `publish-packages.yml`, jobs `fe-build`, `fe-release` |
| `harvest` image | `X.Y.Z` | `vX.Y.Z` | `publish-docker-image.yml` |

- A line runs only when its sources changed since its newest tag. The be line's sources are the folders
  `packable-projects.sh` prints, `Directory.*.props`, `Directory.Build.targets`, `global.json` and
  `to-extract/be/packages/Analyzers`; a source reader change releases nothing.
- `{be,fe}-build` versions, builds, tests, packs and checks with read-only rights and uploads the archive.
  `{be,fe}-release`, not the build job, holds the tag-push and `packages: write` rights; it runs no build or install, pushes
  the tag, then publishes exactly that archive.
- Registry: packages publish to GitHub Packages only while they are prototypes; nothing is mirrored to nuget.org.
- Delete: `gh workflow run publish-packages.yml -f unlist=11.0.3-beta` (the family) or `-f unlist='<id>@<version> …'`;
  it publishes nothing and deletes the named versions from GitHub Packages (it has no unlist): a deleted version
  cannot be restored, and its number is burned. Like every publishing job it runs only when armed (below).
- No release commit, no GitHub Release for `be-v` / `fe-v`; the notes are the commit log between tags.
- Arming, once per repo: the repository variable `PUBLISH_PACKAGES=true`; the `be-release` job pushes to GitHub Packages
  (`https://nuget.pkg.github.com/wod-sdk-beta/index.json`) with the workflow's `GITHUB_TOKEN`, so the push needs no
  policy or secret.
  Restores (the build jobs, the image) read the org secret `WOD_PACKAGES_TOKEN` through `NuGet.config` and `.npmrc`.
  npm: the `fe-release` job pushes `@wod-sdk-beta/fe-scfd` to GitHub Packages the same way; `next-version.sh fe` reads the
  registry too, so arming needs no seed tag.
