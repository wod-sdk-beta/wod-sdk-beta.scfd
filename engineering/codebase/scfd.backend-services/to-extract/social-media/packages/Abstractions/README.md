# WoW2.Sdk.Beta.Be.SocialMedia.Abstractions

Social media constants shared by readers, registration rules and media policies. It references nothing and holds no SCFD type.

| Namespace | Holds |
|---|---|
| `Telegram.Constants` | `TelegramConstants` — `Host`, the host of a channel's address, preview page and message permalinks |
| `Instagram.Constants` | `InstagramConstants` — `Host`, `ApexHost`, the hosts of an account's address, and `CdnHostSuffix`, `FacebookCdnHostSuffix`, the host suffixes of the media CDNs its images come from |

The package is bound for its own social media repo. Until that repo exists it lives in the SCFD repository under
`to-extract/social-media/`, is packed and published on SCFD's `be-v*` line, and is read by SCFD (never the other way).

```bash
dotnet add package WoW2.Sdk.Beta.Be.SocialMedia.Abstractions --prerelease
```
