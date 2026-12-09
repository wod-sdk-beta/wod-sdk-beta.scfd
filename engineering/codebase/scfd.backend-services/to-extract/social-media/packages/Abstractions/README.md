# WoW2.Sdk.Beta.Be.SocialMedia.Abstractions

What a post source is on a social platform: its type and read method, the read methods each type allows, and each platform's host, address shape and handle pattern. Shared by readers, registration rules, validation and media policies. It references the kernel only and holds no SCFD type.

| Namespace | Holds |
|---|---|
| `PostSources.Enums` | `PostSourceType` — the platform a source publishes on; `PostSourceReadMethod` — the way a source is read |
| `PostSources.Constants` | `PostSourceTypeConstants` — `ReadMethods`, the read methods each type allows, and `AllowsReadMethod`: Telegram `Page`; Instagram `Api`; X, Facebook, WhatsApp, YouTube, Threads and TikTok `Page`; Web `Page`, `Sitemap`, `Feed`, `Api` |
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

The package is bound for its own social media repo. Until that repo exists it lives in the SCFD repository under
`to-extract/social-media/`, is packed and published on SCFD's `be-v*` line, and is read by SCFD (never the other way).

```bash
dotnet add package WoW2.Sdk.Beta.Be.SocialMedia.Abstractions --prerelease
```
