# WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Abstractions

The Telegram contracts for a post source: its address host, the exact form of a channel's address and its handle pattern with the regular expression compiled from it. It references nothing. It is not packed yet: it is a project library, read by `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions`, until it is extracted.

| Namespace | Holds |
|---|---|
| `WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Constants` | `TelegramConstants` — `Host` (`t.me`); `UrlPrefix` (`https://t.me/`); `ChannelPattern`, the pattern of a channel's public username; `ChannelRegex()`, its compiled `Regex` |
