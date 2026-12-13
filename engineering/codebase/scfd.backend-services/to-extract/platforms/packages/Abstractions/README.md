# WoD.Sdk.Beta.Be.Platforms.Abstractions.ToExtract

The platforms contracts: platforms and their taxonomies. It references `WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract` and `WoD.Sdk.Beta.Be.Eca.Domain.ToExtract` (`ContentSourceReadMethod`, one way). It is not packed yet: it is a project library, read by SCFD, until it is extracted. Lead doc: [platforms.md](../../platforms.md).

| Namespace | Holds |
|---|---|
| `Platforms.Models` | `IPlatform` — a product an organization runs where content is published: `Key`, `Name`, `Url`, `Type`, `InstanceType`, `OrganizationKey` (the organization that runs it) |
| `Platforms.Enums` | `PlatformType`, `PlatformInstanceType` — the platform kind and instance enums; `PlatformInstanceType.Other` is a platform that is none of the named ones, such as any website |
| `Platforms.Addresses.Models`, `Platforms.Addresses.Constants` | `PlatformAddressShape` — an address's `Prefix`, `Suffix`, `HandleName` and `HandlePattern`, with `Describe()` and `Matches(Uri)`; `PlatformAddressShapes` — each named platform's host, prefix, suffix and handle pattern, and `ByInstanceType`, the shape of every named platform |
| `Platforms.ReadMethods` | `PlatformReadMethodsAttribute` — the ways a platform's content sources may be read, its default first, on each `PlatformInstanceType` member; `PlatformReadMethods` — `Of` and `DefaultOf` (the first declared), read once into frozen maps |
| `Platforms.Taxonomies.Models` | `ITaxonomy` — a platform's catalog category tree; no members yet |
