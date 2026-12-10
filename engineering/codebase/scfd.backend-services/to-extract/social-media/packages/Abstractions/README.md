# WoW2.Sdk.Beta.Be.SocialMedia.Abstractions

What a post source is on a social platform: its type and read method, the read methods each type allows, and each platform's host, address shape and handle pattern. Shared by readers, registration rules, validation and media policies. It references the kernel only and holds no SCFD type.

| Namespace | Holds |
|---|---|
| `PostSources.Enums` | `PostSourceType` — the platform a source publishes on; `PostSourceReadMethod` — the way a source is read |
| `PostSources.Models` | `PostSourceAddressShape` — a platform's address shape: `Prefix`, `Suffix`, `HandleName` and the `HandlePattern` regex; `Describe()` states it, `Matches(Uri)` checks an address against it |
| `PostSources.Constants` | `PostSourceTypeConstants` — `ReadMethods`, the read methods each type allows, and `AllowsReadMethod`: Telegram `Page`; Instagram `Api`; X, Facebook, WhatsApp, YouTube, Threads and TikTok `Page`; Web `Page`, `Sitemap`, `Feed`, `Api`; and `AddressShapes`, the `PostSourceAddressShape` of every type but Web |
| `Telegram.Constants` | `TelegramConstants` — `Host`, the host of a channel's address, preview page and message permalinks; `UrlPrefix`; `ChannelPattern` |
| `Instagram.Constants` | `InstagramConstants` — `Host`, `ApexHost`, the hosts of an account's address; `CdnHostSuffix`, `FacebookCdnHostSuffix`, the host suffixes of the media CDNs its images come from; `UrlPrefix`, `UrlSuffix`; `AccountPattern` |
| `X.Constants` | `XConstants` — `Host`, `UrlPrefix`, `HandlePattern` |
| `Facebook.Constants` | `FacebookConstants` — `Host`, `UrlPrefix`, `UsernamePattern` |
| `WhatsApp.Constants` | `WhatsAppConstants` — `Host`, `UrlPrefix`, `ChannelIdPattern` |
| `YouTube.Constants` | `YouTubeConstants` — `Host`, `UrlPrefix`, `HandlePattern` |
| `Threads.Constants` | `ThreadsConstants` — `Host`, `UrlPrefix`, `HandlePattern` |
| `TikTok.Constants` | `TikTokConstants` — `Host`, `UrlPrefix`, `HandlePattern` |

A source's address is exactly its platform's: `https://t.me/{channel}`, `https://www.instagram.com/{account}/`, `https://x.com/{handle}`,
`https://www.facebook.com/{username}`, `https://www.whatsapp.com/channel/{id}`, `https://www.youtube.com/@{handle}`,
`https://www.threads.com/@{handle}` and `https://www.tiktok.com/@{handle}`; a website takes any absolute http or https address.
`AddressShapes[type].Matches(url)` reads `Uri.AbsoluteUri` and accepts the address only when it is exactly the prefix, a handle
matching the platform's pattern, and the suffix: no query, fragment or other segment. The handle patterns compile inside the
package, so it still references the kernel alone; the FluentValidation rule over them is
[`WoW2.Sdk.Beta.Be.SocialMedia.Validation`](../Validation/README.md).

- The address has no query, fragment or trailing slash, except Instagram's own trailing `/`; a Telegram address has no `/s/` preview segment.
- A handle is written without `@`; a WhatsApp channel id keeps the case WhatsApp issues.
- `AllowsReadMethod` is false for any other pair, an undefined type or an undefined read method; `Matches` is false for a query, a fragment or another segment.
- `Describe()` returns text such as `https://x.com/{handle} where the handle matches ^[a-z0-9_]{1,15}$`.

The package is bound for its own social media repo. Until that repo exists it lives in the SCFD repository under
`to-extract/social-media/`, is packed and published on SCFD's `be-v*` line, and is read by SCFD (never the other way).

```bash
dotnet add package WoW2.Sdk.Beta.Be.SocialMedia.Abstractions --prerelease
```
