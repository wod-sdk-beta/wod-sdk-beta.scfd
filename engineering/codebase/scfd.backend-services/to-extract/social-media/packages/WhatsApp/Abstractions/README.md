# WoD.Sdk.Beta.Be.SocialMedia.WhatsApp.Abstractions

The WhatsApp contracts for a post source: its address host, the exact form of a channel's address and its channel id pattern with the regular expression compiled from it. It references nothing. It is not packed yet: it is a project library, read by `WoW2.Sdk.Beta.Be.SocialMedia.Abstractions`, until it is extracted.

| Namespace | Holds |
|---|---|
| `WoD.Sdk.Beta.Be.SocialMedia.WhatsApp.Constants` | `WhatsAppConstants` — `Host` (`www.whatsapp.com`); `UrlPrefix` (`https://www.whatsapp.com/channel/`); `ChannelIdPattern`; `ChannelIdRegex()`, its compiled `Regex` |
