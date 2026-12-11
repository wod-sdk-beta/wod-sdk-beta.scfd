# WoD.Sdk.Beta.Be.Parties.Abstractions

The parties contracts: persons, organizations and the brands they carry. It references `WoW2.Sdk.Beta.Be.Files.Abstractions` and `WoD.Sdk.Beta.Be.Countries.Abstractions`. It is not packed yet: it is a project library, read by SCFD, until it is extracted. Lead doc: [parties.md](../../parties.md).

| Namespace | Holds |
|---|---|
| `Parties.Models` | `IParty` — a person or an organization; no members yet |
| `Parties.Organizations.Models` | `IOrganization : IParty` — a legal entity: `LegalName`, `LegalForm`, `RegistrationNumber` (null when not published), `Country` |
| `Parties.Organizations.Constants` | `OrganizationConstants` — `MaxLegalNameLength` (256), `MaxLegalFormLength` (128), `MaxRegistrationNumberLength` (64) |
| `Parties.Brands.Models` | `IBrand` — the public name a person or an organization carries: `Name`, `Description`, `Logo` |
