# Platforms

*Last updated: 2026-12-13*

> Where content is published -- platforms and their taxonomies -- bound for the
> `wod-sdk-beta.platforms` repository. Until it exists it lives here, shaped as that repository will be, and SCFD
> references it as a class library, never the other way.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `IPlatform` | a product an organization runs where content is published; web is a kind of platform, not one | a source's type (SCFD's own) | `Key`, `Name`, `Url`, `Type`, `InstanceType`, `OrganizationKey` |
| `ITaxonomy` | a platform's catalog category tree | `ContentSourceCategory` | none yet |

- references OMD (`OrganizationKey`) and ECA's BCL-only `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract` (`ContentSourceReadMethod`), one way: ECA's Domain never references Platforms; ECA's contract and aggregates reference it for `PlatformInstanceType`, and the whole social media family does too
- a source is a website when its `PlatformInstanceType` is `Other`; `PlatformType` keeps the kind (`OfficialWebsite`, `Marketplace`, ...)
- enums: `PlatformType` (`SocialMedia`, `Marketplace`, `Classifieds`, `OfficialWebsite`, `EventFeed`), `PlatformInstanceType` (`Other`, a platform that is none of the named ones, such as any website; `Telegram`, `Instagram`, `Facebook`, `WhatsApp`, `YouTube`, `Threads`, `TikTok`, `X`)
- read methods: each `PlatformInstanceType` member carries `[PlatformReadMethods(...)]`, the ways its content sources may be read, its default first (`Other`: `Page`, `Sitemap`, `Feed`, `Api`; `Instagram`: `Api`; every other named platform: `Page`); `PlatformReadMethods` reads them once into frozen maps behind a `Lazy` (`Of`, `DefaultOf`); reading content stays ECA's concept, so the enum lives in ECA's Domain, never here
- a platform package's declared data is checked by its own tests before it ships (`tests/Platforms.Tests.Unit`: every `PlatformInstanceType` member declares at least one read method, and the table is pinned), and consumers never re-validate it at run time
- not packed: it ships as a package once its contracts settle
- carries only what SCFD maps today; the rest waits in `## Later` (developer, 2026-12-11)
- platform records: each named network's package ships its own (`InstagramPlatform` first); SCFD declares its websites -> [social media](../eca/packages/SocialMedia/social-media.md)
- the model behind it: [real-world model](../../../../architecture/real-world-model/real-world-model.md)

## Later

- `IMarket` -- the country and language a platform serves
- `ISurface` -- a feed, stories, a channel, a group, a catalog or an event calendar
- `IBot` -- software acting on a platform for an organization
- `IPlatform.Components` and `PlatformComponentType` (19 members grouped Presence, Posts, Messaging, Listings), dropped 2026-12-11, last built in `de4ab6c4`
