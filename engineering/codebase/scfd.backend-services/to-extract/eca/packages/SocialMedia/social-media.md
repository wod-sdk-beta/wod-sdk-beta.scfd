# Social media

> The named networks as platforms, bound for its own repository; SCFD references them as class libraries until they are extracted.

## What a platform package holds

| Item | Is | Instagram | Other networks |
|---|---|---|---|
| Platform record | the `IPlatform` record: key, name, address, type, instance, organization key | `InstagramPlatform` | to add, one per network |
| Constants | hosts, address prefix and suffix, account name pattern | `InstagramConstants` | built for all 8 |
| Address validation | account address rules for a source | `PlatformAddressShapes` in Platforms and ECA's `ContentSourceSpecChecks`, keyed by `PlatformInstanceType` | built for all 8 |
| Media hosts | CDN hosts an image fetch may read | `CdnHostSuffix`, `FacebookCdnHostSuffix` | per network, later |
| Account address parsing | name <-> address both ways | later | later |
| Post address forms | permalink shapes, such as `/p/{code}` and `/reel/{code}` | later | later |
| Read access | how a source reads it: official API, quota, token | stays in SCFD `sources/Instagram` (Graph API Business Discovery) | stays with each reader |
| Surfaces | feed, reels, stories, channels | Platforms `## Later` | Platforms `## Later` |
| Owner | the organization running it: `IPlatform.OrganizationKey`, `meta` for Instagram (`InstagramConstants.OrganizationKey`) | to add with each record | to add with each record |

- carries only what SCFD maps today; the rest waits in this table's `later` cells (developer, 2026-12-11)
- the model behind it: [real-world model](../../../../../../architecture/real-world-model/real-world-model.md)

*Last updated: 2026-12-11*
- part of ECA since 2026-12-12 (developer): it moved into `to-extract/eca/packages/SocialMedia` (its own folder under `to-extract` before), and its ids gained the `Eca.` segment: `WoD.Sdk.Beta.Be.Eca.SocialMedia.*`; see [ECA](../../eca.md)
