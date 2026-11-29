# scripts/

Release helpers `publish-packages.yml` calls, and `lanes.sh`, the local lanes' runner; each runs from anywhere in the
repository.

| Script | Does |
|---|---|
| `next-version.sh be\|fe` | prints the next version: `10.y.z-beta` from the newest `be-v*` tag; `0.0.z` from the higher of the newest `fe-v*` tag and npm |
| `test-next-version.sh` | tests the version logic in throwaway repositories (CI: the delivery workflow's release-scripts check) |
| `packable-projects.sh` | prints the be line's packable projects, sorted: `packages/*` (Harvest.*) and `sources/*/WoW.Two.Sdk.Beta.Be.Sources.*`; the pack loop and every script below that names the family read it |
| `verify-release-packages.sh <dir> <version> <commit>` | one nupkg and snupkg per packable project: id, version, MIT, README, commit, assembly; be sdk floor = the `BackendSdkVersion` pin; family at one version |
| `test-verify-release-packages.sh` | verifies that only Harvest dependencies share the release version, while the core pin and independent provider packages retain their own versions |
| `verify-published-packages.sh <version> \| --list` | polls nuget.org until every id shows the version; `--list` prints the ids and calls nothing |
| `pack-smoke.sh <dir> <version>` | restores the packed family in a throwaway consumer and compiles both forms and the test kit |
| `unlist-packages.sh [--list] <version> \| <id>@<version> …` | unlists a family version, or the named versions, on nuget.org with the trusted-publishing key; skips any never published; `--list` prints the targets and calls nothing |
| [`brand/`](brand/brand.md) | SCFD's brand scripts: rebuild the SVG masters, export the product icons and rasters, verify both |
| `lanes.sh build\|up\|rebuild\|status\|down\|logs <lane>` | the two local SCFD lanes (Ocharo 18451, Haven 18452) from one image, `harvest:master-local`, built from the working tree with the console built on the host: `rebuild` builds, recreates both lanes and prints each console's `version` and `sourceRevision` (`deployment/local-lanes/local-lanes.md`) |

## Releases

| Artifact | Line | Tag | Workflow |
|---|---|---|---|
| NuGet family | `10.y.z-beta` | `be-v{version}` | `publish-packages.yml`, job `be` |
| `@wow-two-beta/fe-harvest` | `0.0.z` | `fe-v{version}` | `publish-packages.yml`, job `fe` |
| `harvest` image | `X.Y.Z` | `vX.Y.Z` | `publish-docker-image.yml` |

- A job runs only when its sources changed since its newest tag; the tag is pushed before the publish.
- Unlist: `gh workflow run publish-packages.yml -f unlist=10.0.3-beta` (the family) or `-f unlist='<id>@<version> …'`;
  it publishes nothing, needs the policy's unlist scope, and relisting stays in nuget.org's web UI.
- No release commit, no GitHub Release for `be-v` / `fe-v`; the notes are the commit log between tags.
- Arming, once per repo: nuget.org trusted-publishing policy for `publish-packages.yml`, then the repository variable
  `PUBLISH_PACKAGES=true`. npm: publish `0.0.1` by hand and add the trusted publisher; `next-version.sh fe` reads npm, so no tag.
