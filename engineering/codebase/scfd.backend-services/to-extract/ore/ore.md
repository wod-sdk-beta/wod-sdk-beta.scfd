# ORE

*Last updated: 2026-12-12*

> The URL helpers ECA's category paths use, bound for the `wod-sdk-beta.ore` repository (developer, 2026-12-12). Until it
> exists it lives here, shaped as that repository will be, and SCFD and ECA reference it as a class library, never the
> other way. What else the repository holds is not decided.

| Project | Holds | Used by |
|---|---|---|
| `WoD.Sdk.Beta.Be.Ore.Urls` (`packages/Urls`) | `UrlParts`: `AbsoluteOf`, `HostOf`, `Normalize` | `ContentSourceCategoryPathParser` in `WoD.Sdk.Beta.Be.Eca.Abstractions` |

- references no other layer
- not packed: it ships as a package once its contracts settle
- the helpers moved out of `ContentSourceCategoryPathParser`, where they were private (developer, 2026-12-12)
