# ORE

*Last updated: 2026-12-14*

> The URL helpers ECA's category paths use, bound for the `wod-sdk-beta.ore` repository (developer, 2026-12-12). Until it
> exists it lives here, shaped as that repository will be, and SCFD and ECA reference it as a class library, never the
> other way. What else the repository holds is not decided.

| Project | Holds | Used by |
|---|---|---|
| `WoD.Sdk.Beta.Be.Ore.Urls.ToExtract` (`packages/Urls`) | `UrlParts`: `AbsoluteOf`, `HostOf`, `Normalize` | nothing yet: ECA's category routes follow one canonical format and need no URL code (developer, 2026-12-13) |
| `WoD.Sdk.Beta.Be.Ore.Testing.ToExtract` (`packages/Testing`) | `UrlChecks.FailureOf`: the URL rules a declared address meets ([README](packages/Testing/README.md)) | the ECA test kit's `ContentSourceSpecChecks` |

- references no other layer
- not packed: it ships as a package once its contracts settle
- the helpers moved out of ECA's former category path parser, where they were private (developer, 2026-12-12)
- the URL checks are a test kit of their own, not part of `Urls`: they speak test-failure wording a runtime consumer of the
  helpers would never take (lego grain; developer, 2026-12-14)
