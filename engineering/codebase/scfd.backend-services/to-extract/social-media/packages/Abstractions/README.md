# WoW2.Sdk.Beta.Be.SocialMedia.Abstractions

What a post source is on a social platform: its type and read method, the read methods each type allows, and each platform's address shape. Shared by readers, registration rules, validation and media policies. It holds no SCFD type and references the platform projects below, nothing else.

| Namespace | Holds |
|---|---|
| `PostSources.Enums` | `PostSourceType` — the platform a source publishes on; `PostSourceReadMethod` — the way a source is read |
| `PostSources.Models` | `PostSourceAddressShape` — a platform's address shape: `Prefix`, `Suffix`, `HandleName` and the `HandlePattern` regex; `Describe()` states it, `Matches(Uri)` checks an address against it |
| `PostSources.Constants` | `PostSourceTypeConstants` — `ReadMethods`, the read methods each type allows, and `AllowsReadMethod`: Telegram `Page`; Instagram `Api`; X, Facebook, WhatsApp, YouTube, Threads and TikTok `Page`; Web `Page`, `Sitemap`, `Feed`, `Api`; and `AddressShapes`, the `PostSourceAddressShape` of every type but Web, built from the platforms' own constants and regexes |

## Platforms

Each platform is its own project beside this one, under `to-extract/social-media/packages/{Platform}/Abstractions/`. It owns the
platform's constants and the regular expression compiled from its handle pattern (`{Kind}Pattern` is the string, `{Kind}Regex()` the
compiled `Regex`), is not packable yet and references nothing (`CheckSocialMediaPlatformIsolation` in `Directory.Build.targets`).
This project references all eight; a consumer that needs one platform's constants takes it through this project.

| Project | Namespace | Holds |
|---|---|---|
| `WoD.Sdk.Beta.Be.SocialMedia.Telegram.Abstractions` | `WoD.Sdk.Beta.Be.SocialMedia.Telegram.Constants` | `TelegramConstants` — `Host`, the host of a channel's address, preview page and message permalinks; `UrlPrefix`; `ChannelPattern`; `ChannelRegex()` |
| `WoD.Sdk.Beta.Be.SocialMedia.Instagram.Abstractions` | `WoD.Sdk.Beta.Be.SocialMedia.Instagram.Constants` | `InstagramConstants` — `Host`, `ApexHost`, the hosts of an account's address; `CdnHostSuffix`, `FacebookCdnHostSuffix`, the host suffixes of the media CDNs its images come from; `UrlPrefix`, `UrlSuffix`; `AccountPattern`; `AccountRegex()` |
| `WoD.Sdk.Beta.Be.SocialMedia.X.Abstractions` | `WoD.Sdk.Beta.Be.SocialMedia.X.Constants` | `XConstants` — `Host`, `UrlPrefix`, `HandlePattern`; `HandleRegex()` |
| `WoD.Sdk.Beta.Be.SocialMedia.Facebook.Abstractions` | `WoD.Sdk.Beta.Be.SocialMedia.Facebook.Constants` | `FacebookConstants` — `Host`, `UrlPrefix`, `UsernamePattern`; `UsernameRegex()` |
| `WoD.Sdk.Beta.Be.SocialMedia.WhatsApp.Abstractions` | `WoD.Sdk.Beta.Be.SocialMedia.WhatsApp.Constants` | `WhatsAppConstants` — `Host`, `UrlPrefix`, `ChannelIdPattern`; `ChannelIdRegex()` |
| `WoD.Sdk.Beta.Be.SocialMedia.YouTube.Abstractions` | `WoD.Sdk.Beta.Be.SocialMedia.YouTube.Constants` | `YouTubeConstants` — `Host`, `UrlPrefix`, `HandlePattern`; `HandleRegex()` |
| `WoD.Sdk.Beta.Be.SocialMedia.Threads.Abstractions` | `WoD.Sdk.Beta.Be.SocialMedia.Threads.Constants` | `ThreadsConstants` — `Host`, `UrlPrefix`, `HandlePattern`; `HandleRegex()` |
| `WoD.Sdk.Beta.Be.SocialMedia.TikTok.Abstractions` | `WoD.Sdk.Beta.Be.SocialMedia.TikTok.Constants` | `TikTokConstants` — `Host`, `UrlPrefix`, `HandlePattern`; `HandleRegex()` |

A source's address is exactly its platform's: `https://t.me/{channel}`, `https://www.instagram.com/{account}/`, `https://x.com/{handle}`,
`https://www.facebook.com/{username}`, `https://www.whatsapp.com/channel/{id}`, `https://www.youtube.com/@{handle}`,
`https://www.threads.com/@{handle}` and `https://www.tiktok.com/@{handle}`; a website takes any absolute http or https address.
`AddressShapes[type].Matches(url)` reads `Uri.AbsoluteUri` and accepts the address only when it is exactly the prefix, a handle
matching the platform's pattern, and the suffix: no query, fragment or other segment. The handle regexes compile inside the platform
projects, so no project here takes more than the BCL; the FluentValidation rule over them is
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
