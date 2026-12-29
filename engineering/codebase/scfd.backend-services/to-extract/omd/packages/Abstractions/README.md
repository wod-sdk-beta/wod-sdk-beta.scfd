# WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract

The OMD contracts: organizations and the brands they carry. It references `WoD.Sdk.Beta.Be.Abstractions` and
`WoD.Sdk.Beta.Be.Files.Abstractions`, and the project `WoD.Sdk.Beta.Be.Abstractions.ToExtract` (the staged core kernel piece,
bound for `WoD.Sdk.Beta.Be.Abstractions`, that holds the typed string key pieces `IStringKey<TSelf>`, `StringKeys.IsValid<TKey>`
and `StringKeyJsonConverter<TKey>`; one way, the kernel never references OMD). It is not packed yet: it is a project library,
read by SCFD, until it is extracted. Lead doc: [omd.md](../../omd.md).

| Namespace | Holds |
|---|---|
| `Organizations.Models` | `OrganizationKey` — an organization's key, a record struct over a string (`Value`, `MaxLength` 64, `Pattern`) and an `IStringKey<OrganizationKey>` of the kernel, so `StringKeys.IsValid<OrganizationKey>` checks its text and the kernel's `StringKeyJsonConverter<OrganizationKey>` reads and writes it as a plain string; `IOrganization : IHasKey<OrganizationKey>` — a legal entity |
| `Organizations.Models` (specs) | `OrganizationSpec` — an organization declared in code: `Key`, `Name`; `Organizations.Constants/OrganizationConstants` — its name bound |
| `Brands.Models` (specs) | `BrandSpec` — a brand declared in code, its description in every language it is shown in; `Brands.Constants/BrandConstants` — its key, name, description and logo bounds (a derived publisher takes the same values) |
| `Brands.Models` | `IBrand` — the public name an organization carries: `Key`, `Name`, `Description`, `Logo`, `OrganizationKey` |
