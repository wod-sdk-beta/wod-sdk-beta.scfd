# scripts/

Release helpers `publish-packages.yml` calls, and `lanes.sh`, the local lanes' runner; each runs from anywhere in the
repository.

| Script | Does |
|---|---|
| `next-version.sh be\|fe` | prints the next version: `11.y.z-beta` from the newest `be-v*` tag; `0.0.z` from the higher of the newest `fe-v*` tag and npm |
| `test-next-version.sh` | tests the version logic in throwaway repositories (CI: the delivery workflow's release-scripts check) |
| `packable-projects.sh` | prints the be line's packable projects, sorted: `packages/*` (Scfd.*) and `sources/*/WoW.Two.Sdk.Beta.Be.Scfd.Sources.*` and `sources/*/WoW.Two.Sdk.Beta.Be.Scfd.Collection` and `sources/*/WoW.Two.Sdk.Beta.Be.Scfd.Collection.*`, and `delivery/*/WoW.Two.Sdk.Beta.Be.Scfd.Delivery.*` (the Delivery family), and `to-extract/*/packages/*` (the social media, social media validation and validation formats packages, each named for its future repo); the pack loop and every script below that names the family read it |
| `verify-release-packages.sh <dir> <version> <commit>` | one nupkg and snupkg per packable project: id, version, MIT, README, commit, assembly; be sdk floor = the `BackendSdkVersion` pin; family at one version |
| `test-verify-release-packages.sh` | verifies that only SCFD dependencies share the release version, while the core pin and independent provider packages retain their own versions |
| `verify-published-packages.sh <version> \| --list` | polls nuget.org until every id shows the version; `--list` prints the ids and calls nothing |
| `pack-smoke.sh <dir> <version>` | restores the packed family in a throwaway consumer and compiles both forms and the test kit |
| `unlist-packages.sh [--list] <version> \| <id>@<version> …` | unlists a family version, or the named versions, on nuget.org with the trusted-publishing key; skips any never published; `--list` prints the targets and calls nothing |
| [`brand/`](brand/brand.md) | SCFD's brand scripts: rebuild the SVG masters, export the product icons and rasters, verify both |
| `lanes.sh build\|up\|rebuild\|status\|down\|logs <lane>\|instagram <lane>` | the two local SCFD lanes (Ocharo 18451, Haven 18452) from one image, `scfd:master-local`, built from the working tree with the console built on the host: `rebuild` builds, recreates both lanes and prints each console's `version` and `sourceRevision`; `instagram` asks for a token, account ID and Graph version, writes the three `SCFD_INSTAGRAM_*` keys into the lane's `.env` (mode 600) and recreates that lane's `scfd` container (`deployment/local-lanes/local-lanes.md`) |
| `test-lanes-instagram.sh` | tests the `lanes.sh instagram` env file writer through its test seam (`LANES_ENV_DIR`, `LANES_NO_DOCKER=1`) in throwaway folders with fake values and no docker call: keys replaced in place, a repeat dropped, missing keys appended, mode 600; bad answers leave the file untouched (CI: the release-scripts check) |

## Releases

Package publishing is paused (developer, 2026-12-11): `publish-packages.yml` runs only by hand (`workflow_dispatch`); a push or tag publishes no package. The image still publishes.

| Artifact | Line | Tag | Workflow |
|---|---|---|---|
| NuGet family | `11.y.z-beta` | `be-v{version}` | `publish-packages.yml`, jobs `be-build`, `be-release` |
| `@wow-two-beta/fe-scfd` | `0.0.z` | `fe-v{version}` | `publish-packages.yml`, jobs `fe-build`, `fe-release` |
| `harvest` image | `X.Y.Z` | `vX.Y.Z` | `publish-docker-image.yml` |

- A line runs only when its sources changed since its newest tag. The be line's sources are the folders
  `packable-projects.sh` prints, `Directory.*.props`, `Directory.Build.targets`, `global.json` and
  `tools/InterfaceDocumentation`; a source reader change releases nothing.
- `{be,fe}-build` versions, builds, tests, packs and checks with read-only rights and uploads the archive.
  `{be,fe}-release` alone holds the tag-push and OIDC rights; it runs no build or install, pushes the tag, then
  publishes exactly that archive.
- Unlist: `gh workflow run publish-packages.yml -f unlist=11.0.3-beta` (the family) or `-f unlist='<id>@<version> …'`;
  it publishes nothing, needs the policy's unlist scope, and relisting stays in nuget.org's web UI.
- No release commit, no GitHub Release for `be-v` / `fe-v`; the notes are the commit log between tags.
- Arming, once per repo: nuget.org trusted-publishing policy for `publish-packages.yml` covering both prefixes,
  `WoW2.Sdk.Beta.Be.Scfd.*` and `WoW2.Sdk.Beta.Be.Scfd.Sources.*` (the first run pushes all 9 ids), then the repository
  variable `PUBLISH_PACKAGES=true`. npm: publish `0.0.1` by hand and add the trusted publisher; `next-version.sh fe` reads npm, so no tag.
