# WoD.Sdk.Beta.Be.Platforms.Abstractions

The platforms contracts: platforms, the accounts on them and their taxonomies. It references `WoD.Sdk.Beta.Be.Parties.Abstractions`. It is not packed yet: it is a project library, read by SCFD, until it is extracted. Lead doc: [platforms.md](../../platforms.md).

| Namespace | Holds |
|---|---|
| `Platforms.Models` | `IPlatform` — a product an organization runs where content is published: `Key`, `Name`, `Url`, `OwnerKey?`, `Type`, `InstanceType`, `Components` |
| `Platforms.Enums` | `PlatformType`, `PlatformInstanceType` and `PlatformComponentType` — the platform kind, instance and component enums |
| `Platforms.Accounts.Models` | `IAccount` — an identity on one platform, owned by a brand or a party: `Key`, `PlatformKey`, `Name`, `Url`, `OwnerKey` (null when unknown) |
| `Platforms.Taxonomies.Models` | `ITaxonomy` — a platform's catalog category tree; no members yet |
