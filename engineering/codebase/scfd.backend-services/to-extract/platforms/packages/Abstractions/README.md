# WoD.Sdk.Beta.Be.Platforms.Abstractions

The platforms contracts: platforms and their taxonomies. It references `WoD.Sdk.Beta.Be.Omd.Abstractions`. It is not packed yet: it is a project library, read by SCFD, until it is extracted. Lead doc: [platforms.md](../../platforms.md).

| Namespace | Holds |
|---|---|
| `Platforms.Models` | `IPlatform` — a product an organization runs where content is published: `Key`, `Name`, `Url`, `Type`, `InstanceType`, `OrganizationKey` (the organization that runs it) |
| `Platforms.Enums` | `PlatformType`, `PlatformInstanceType` — the platform kind and instance enums |
| `Platforms.Taxonomies.Models` | `ITaxonomy` — a platform's catalog category tree; no members yet |
