# ORE

*Last updated: 2026-12-29*

> URL helpers and URL checks bound for the `wod-sdk-beta.ore` repository (developer, 2026-12-12). That repository exists
> and holds the ORE family for outbound requests: HTTP, page fetching, challenges, sessions, the browser route, solvers and
> a test kit. These two projects have not moved into it; until they do they live here.

| Project | Holds | Used by |
|---|---|---|
| `WoD.Sdk.Beta.Be.Ore.Urls.ToExtract` (`packages/Urls`) | `UrlParts`: `AbsoluteOf`, `HostOf`, `Normalize` | no project: ECA's category routes follow one canonical format and need no URL code (developer, 2026-12-13) |
| `WoD.Sdk.Beta.Be.Ore.Testing.ToExtract` (`packages/Testing`) | `UrlChecks.FailureOf`: the URL rules a declared address meets ([README](packages/Testing/README.md)) | the ECA test kit's `ContentSourceSpecChecks` |

- not packed: it ships as a package once its contracts settle
- the repository already has a test kit named `WoD.Sdk.Beta.Be.Ore.Testing`, so `UrlChecks` moves into that package
- the helpers moved out of ECA's former category path parser, where they were private (developer, 2026-12-12)
- the URL checks are a test kit of their own, not part of `Urls`: they speak test-failure wording a runtime consumer of the
  helpers would never take (lego grain; developer, 2026-12-14)

## Layer rules

`Directory.Build.targets` of this folder refuses a wrong reference before it resolves: an ORE project references the SDK and
ORE's own projects only, never another layer and never SCFD.
