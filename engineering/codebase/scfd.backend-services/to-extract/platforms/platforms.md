# Platforms

*Last updated: 2026-12-12*

> Where content is published -- platforms and their taxonomies -- bound for the
> `wod-sdk-beta.platforms` repository. Until it exists it lives here, shaped as that repository will be, and SCFD
> references it as a class library, never the other way.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `IPlatform` | a product an organization runs where content is published; web is a kind of platform, not one | `PostSourceType` | `Key`, `Name`, `Url`, `Type`, `InstanceType`, `OrganizationKey` |
| `ITaxonomy` | a platform's catalog category tree | `ContentSourceCategory` | none yet |

- references OMD only (`OrganizationKey`)
- enums: `PlatformType` (`SocialMedia`, `Marketplace`, `Classifieds`, `OfficialWebsite`, `EventFeed`), `PlatformInstanceType` (`Website`, `Telegram`, `Instagram`, `Facebook`, `WhatsApp`, `YouTube`, `Threads`, `TikTok`, `X`)
- not packed: it ships as a package once its contracts settle
- carries only what SCFD maps today; the rest waits in `## Later` (developer, 2026-12-11)
- platform records: each named network's package ships its own (`InstagramPlatform` first); SCFD declares its websites -> [social media](../eca/packages/SocialMedia/social-media.md)
- the model behind it: [real-world model](../../../../architecture/real-world-model/real-world-model.md)

## Later

- `IMarket` -- the country and language a platform serves
- `ISurface` -- a feed, stories, a channel, a group, a catalog or an event calendar
- `IBot` -- software acting on a platform for an organization
- `IPlatform.Components` and `PlatformComponentType` (19 members grouped Presence, Posts, Messaging, Listings), dropped 2026-12-11, last built in `de4ab6c4`
