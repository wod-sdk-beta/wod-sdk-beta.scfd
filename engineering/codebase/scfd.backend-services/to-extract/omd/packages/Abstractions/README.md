# WoD.Sdk.Beta.Be.Omd.Abstractions

The OMD contracts: organizations and the brands they carry. It references `WoD.Sdk.Beta.Be.Abstractions`, `WoD.Sdk.Beta.Be.Files.Abstractions` and `WoD.Sdk.Beta.Be.Countries.Abstractions`. It is not packed yet: it is a project library, read by SCFD, until it is extracted. Lead doc: [omd.md](../../omd.md).

| Namespace | Holds |
|---|---|
| `Organizations.Models` | `OrganizationKey` — an organization's key, a record struct over a string (`Value`, `MaxLength` 64, `Pattern`, `IsValid`), with `OrganizationKeyJsonConverter` writing it as a plain string; `IOrganization : IHasKey<OrganizationKey>` — a legal entity |
| `Brands.Models` | `IBrand` — the public name an organization carries: `Key`, `Name`, `Description`, `Logo`, `OrganizationKey` |
