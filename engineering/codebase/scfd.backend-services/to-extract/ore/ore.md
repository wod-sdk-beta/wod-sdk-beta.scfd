# ORE

*Last updated: 2026-12-12*

> The URL helpers ECA's category paths use, bound for the `wod-sdk-beta.ore` repository (developer, 2026-12-12). Until it
> exists it lives here, shaped as that repository will be, and SCFD and ECA reference it as a class library, never the
> other way. What else the repository holds is not decided.

| Project | Holds | Used by |
|---|---|---|
| `WoD.Sdk.Beta.Be.Ore.Urls.ToExtract` (`packages/Urls`) | `UrlParts`: `AbsoluteOf`, `HostOf`, `Normalize` | nothing yet: ECA's category routes follow one canonical format and need no URL code (developer, 2026-12-13) |

- references no other layer
- not packed: it ships as a package once its contracts settle
- the helpers moved out of ECA's former category path parser, where they were private (developer, 2026-12-12)
