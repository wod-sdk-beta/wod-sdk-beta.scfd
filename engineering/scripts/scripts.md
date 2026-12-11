# scripts/

Release helpers `publish-packages.yml` calls, and `lanes.sh`, the local lanes' runner; each runs from anywhere in the
repository.

| Script | Does |
|---|---|
| `next-version.sh be\|fe` | prints the next version: `11.y.z-beta` from the newest `be-v*` tag; `0.0.z` from the higher of the newest `fe-v*` tag and npm |
| `test-next-version.sh` | tests the version logic in throwaway repositories (CI: the delivery workflow's release-scripts check) |
| `packable-projects.sh` | prints the be line's packable projects, sorted: `packages/*` (Scfd.*) and `sources/*/WoD.Sdk.Beta.Be.Scfd.Sources.*` (the OLX source) and `sources/*/WoD.Sdk.Beta.Be.Scfd.Collection` and `sources/*/WoD.Sdk.Beta.Be.Scfd.Collection.*`, and `delivery/*/WoD.Sdk.Beta.Be.Scfd.Delivery.*` (the Delivery family), and `to-extract/*/packages/*` plus `to-extract/eca/packages/SocialMedia/*` (the ECA `WoD.Sdk.Beta.Be.Eca.*` packages, the shared `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` and `.Validation`, and the validation formats package, each named for its future repo; a project whose csproj sets `IsPackable` false, the countries, OMD, ORE, platforms and posts contracts and the eight per-network social media projects, is left out); the pack loop and every script below that names the family read it |
| `verify-release-packages.sh <dir> <version> <commit>` | one nupkg and snupkg per packable project: id, version, MIT, README, commit, assembly; be sdk floor = the `BackendSdkVersion` pin; family (SCFD, Sources, Collection and ECA) at one version; the ECA packages `WoD.Sdk.Beta.Be.Eca.*` never on an SCFD package; the `Eca.SocialMedia.*` packages on the kernel and their own packages alone, at the release version |
| `test-verify-release-packages.sh` | verifies that only SCFD, ECA and `Eca.SocialMedia.*` dependencies share the release version, while the core pin and independent provider packages retain their own versions |
| `verify-published-packages.sh <version> \| --list` | polls GitHub Packages (`gh api` versions of each id, `GH_TOKEN`, 300 s by default) until every id shows the version; `--list` prints the ids and calls nothing |
| `pack-smoke.sh <dir> <version>` | restores the packed family in a throwaway consumer and compiles both forms and the test kit |
| `unlist-packages.sh [--list] <version> \| <id>@<version> …` | unlists a family version, or the named versions, on nuget.org with the trusted-publishing key; skips any never published; `--list` prints the targets and calls nothing; the workflow's delete job runs it after deleting from GitHub Packages |
| [`brand/`](brand/brand.md) | SCFD's brand scripts: rebuild the SVG masters, export the product icons and rasters, verify both |
| `lanes.sh build\|up\|rebuild\|status\|down\|logs <lane>\|instagram <lane>` | the two local SCFD lanes (Ocharo 18451, Haven 18452) from one image, `scfd:master-local`, built from the working tree with the console built on the host: `rebuild` builds, recreates both lanes and prints each console's `version` and `sourceRevision`; `instagram` asks for a token, account ID and Graph version, writes the three `SCFD_INSTAGRAM_*` keys into the lane's `.env` (mode 600) and recreates that lane's `scfd` container (`deployment/local-lanes/local-lanes.md`) |
| `test-lanes-instagram.sh` | tests the `lanes.sh instagram` env file writer through its test seam (`LANES_ENV_DIR`, `LANES_NO_DOCKER=1`) in throwaway folders with fake values and no docker call: keys replaced in place, a repeat dropped, missing keys appended, mode 600; bad answers leave the file untouched (CI: the release-scripts check) |

## Releases

Package publishing is paused (developer, 2026-12-11): `publish-packages.yml` runs only by hand (`workflow_dispatch`); a push or tag publishes no package. The image still publishes.

| Artifact | Line | Tag | Workflow |
|---|---|---|---|
| NuGet family (GitHub Packages, mirrored to nuget.org) | `11.y.z-beta` | `be-v{version}` | `publish-packages.yml`, jobs `be-build`, `be-release`, `be-mirror` |
| `@wod-sdk-beta/fe-scfd` (GitHub Packages) | `0.0.z` | `fe-v{version}` | `publish-packages.yml`, jobs `fe-build`, `fe-release` |
| `harvest` image | `X.Y.Z` | `vX.Y.Z` | `publish-docker-image.yml` |

- A line runs only when its sources changed since its newest tag. The be line's sources are the folders
  `packable-projects.sh` prints, `Directory.*.props`, `Directory.Build.targets`, `global.json` and
  `tools/InterfaceDocumentation`; a source reader change releases nothing.
- `{be,fe}-build` versions, builds, tests, packs and checks with read-only rights and uploads the archive.
  `{be,fe}-release` alone holds the tag-push and `packages: write` rights; it runs no build or install, pushes the tag, then
  publishes exactly that archive.
- Mirror: GitHub Packages is the primary source and nuget.org holds the same version. Job `be-mirror` pushes the
  family to nuget.org after job `be-release` succeeded, by trusted publishing (`NuGet/login`, no stored token). A failed
  mirror re-runs its own job, never a new version. `gh workflow run publish-packages.yml -f mirror_version=<version>`
  plans, builds and publishes nothing: it downloads that existing version from GitHub Packages and mirrors it (without
  symbol packages).
- Delete: `gh workflow run publish-packages.yml -f unlist=11.0.3-beta` (the family) or `-f unlist='<id>@<version> …'`;
  it publishes nothing, deletes the named versions from GitHub Packages (it has no unlist) and then unlists them on
  nuget.org: a deleted version cannot be restored, and its number is burned.
- No release commit, no GitHub Release for `be-v` / `fe-v`; the notes are the commit log between tags.
- Arming, once per repo: the repository variable `PUBLISH_PACKAGES=true`; the `be-release` job pushes to GitHub Packages
  (`https://nuget.pkg.github.com/wod-sdk-beta/index.json`) with the workflow's `GITHUB_TOKEN`, so the push needs no
  policy or secret. The `be-mirror` and delete jobs need nuget.org's trusted-publishing policy for `publish-packages.yml`
  covering these prefixes, `WoD.Sdk.Beta.Be.Scfd.*`, `WoD.Sdk.Beta.Be.Scfd.Sources.*` and `WoD.Sdk.Beta.Be.Eca.*` (the
  `Eca.SocialMedia.*` ids included); until it exists the mirror fails with 403 and its job re-runs once it does.
  Restores (the build jobs, the image) read the org secret `WOD_PACKAGES_TOKEN` through `NuGet.config` and `.npmrc`.
  npm: the `fe-release` job pushes `@wod-sdk-beta/fe-scfd` to GitHub Packages the same way; `next-version.sh fe` reads the registry, so no tag.
