# WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract

The social media platforms' own constants, gathered: this project holds no type of its own and references the platform projects below, nothing else, so a consumer takes all eight through it. The content source's platform, its read methods and its address shapes are ECA's (`WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`: `ContentSources`), keyed by `PlatformInstanceType`; ECA's contract and aggregates do not reference this family.

## Platforms

Each platform is its own project beside this one, under `to-extract/eca/packages/SocialMedia/{Platform}/Abstractions/`. It owns the
platform's constants and the regular expression compiled from its handle pattern (`{Kind}Pattern` is the string, `{Kind}Regex()` the
compiled `Regex`), is not packable yet and references nothing (`CheckSocialMediaPlatformIsolation` in `Directory.Build.targets`).
This project references all eight; a consumer that needs one platform's constants takes it through this project.

| Project | Namespace | Holds |
|---|---|---|
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Abstractions.ToExtract` | `WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Constants` | `TelegramConstants` — `Host`, the host of a channel's address, preview page and message permalinks; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Abstractions.ToExtract` | `WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants` | `InstagramConstants` — `Host`, `ApexHost`, the hosts of an account's address; `CdnHostSuffix`, `FacebookCdnHostSuffix`, the host suffixes of the media CDNs its images come from; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.X.Abstractions.ToExtract` | `WoD.Sdk.Beta.Be.Eca.SocialMedia.X.Constants` | `XConstants` — `Host`, `UrlPrefix`, `HandlePattern`; `HandleRegex()` |; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Facebook.Abstractions.ToExtract` | `WoD.Sdk.Beta.Be.Eca.SocialMedia.Facebook.Constants` | `FacebookConstants` — `Host`, `UrlPrefix`, `UsernamePattern`; `UsernameRegex()` |; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.WhatsApp.Abstractions.ToExtract` | `WoD.Sdk.Beta.Be.Eca.SocialMedia.WhatsApp.Constants` | `WhatsAppConstants` — `Host`, `UrlPrefix`, `ChannelIdPattern`; `ChannelIdRegex()` |; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.YouTube.Abstractions.ToExtract` | `WoD.Sdk.Beta.Be.Eca.SocialMedia.YouTube.Constants` | `YouTubeConstants` — `Host`, `UrlPrefix`, `HandlePattern`; `HandleRegex()` |; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Threads.Abstractions.ToExtract` | `WoD.Sdk.Beta.Be.Eca.SocialMedia.Threads.Constants` | `ThreadsConstants` — `Host`, `UrlPrefix`, `HandlePattern`; `HandleRegex()` |; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.TikTok.Abstractions.ToExtract` | `WoD.Sdk.Beta.Be.Eca.SocialMedia.TikTok.Constants` | `TikTokConstants` — `Host`, `UrlPrefix`, `HandlePattern`; `HandleRegex()` |; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |

A source's address is exactly its platform's: `https://t.me/{channel}`, `https://www.instagram.com/{account}/`, `https://x.com/{handle}`,
`https://www.facebook.com/{username}`, `https://www.whatsapp.com/channel/{id}`, `https://www.youtube.com/@{handle}`,
`https://www.threads.com/@{handle}` and `https://www.tiktok.com/@{handle}`; a website takes any absolute http or https address.
ECA checks it: `PlatformAddressShapes.ByInstanceType[platform].Matches(url)` in `Platforms.Abstractions` reads `Uri.AbsoluteUri` and accepts the
address only when it is exactly the prefix, a handle matching the platform's pattern, and the suffix (no query, fragment or other segment).
The prefixes and patterns have one copy, in Platforms; the platform projects above take their `Host` from it.

- The address has no query, fragment or trailing slash, except Instagram's own trailing `/`; a Telegram address has no `/s/` preview segment.
- A handle is written without `@`; a WhatsApp channel id keeps the case WhatsApp issues.

The package is bound for its own social media repo. Until that repo exists it lives in the SCFD repository under
`to-extract/eca/packages/SocialMedia/`, is packed and published on SCFD's `be-v*` line, and is read by SCFD (never the other way).

```bash
dotnet add package WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract --prerelease
```
