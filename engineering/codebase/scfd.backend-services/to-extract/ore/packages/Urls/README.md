# WoD.Sdk.Beta.Be.Ore.Urls.ToExtract

The URL helpers: the parts of an http address. It references nothing. It is not packed yet: it is a project library, read by ECA (and so by SCFD), until it is extracted. Lead doc: [ore.md](../../ore.md).

| Namespace | Holds |
|---|---|
| `Urls` | `UrlParts` — `AbsoluteOf` (a text as an absolute http or https address, else null), `HostOf` (an address's host without its `www.` label), `Normalize` (a path without trailing slashes, `/` for the root) |
