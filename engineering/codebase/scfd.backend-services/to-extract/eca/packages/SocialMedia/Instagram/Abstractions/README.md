# WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Abstractions.ToExtract

The Instagram contracts for a content source: the account and media CDN hosts and the platform record. It references only
`WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract`, whose `PlatformAddressShapes` holds the address form and pattern. It is not
packed yet: it is a project library, read by `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions.ToExtract`, until it is extracted.

| Namespace | Holds |
|---|---|
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants` | `InstagramConstants` — `Host` (`www.instagram.com`), `ApexHost` (`instagram.com`); `CdnHostSuffix`, `FacebookCdnHostSuffix`, the host suffixes of the media CDNs its images come from; the address prefix, suffix and handle pattern live in `PlatformAddressShapes` in `Platforms.Abstractions` |
