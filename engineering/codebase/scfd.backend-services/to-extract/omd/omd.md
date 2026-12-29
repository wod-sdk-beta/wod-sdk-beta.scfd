# OMD -- Organization Master Data

*Last updated: 2026-12-29*

> OMD holds organization data and where organizations publish (developer, 2026-12-12) -- organizations and
> the brands they carry -- bound for the `wod-sdk-beta.omd` repository (the name OMD was chosen "for now").
> Until it exists it lives here, shaped as that repository will be, and SCFD references it as a class
> library, never the other way. It was the Parties package (its own folder under `to-extract`) before 2026-12-12.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `OrganizationKey` | an organization's key: a lowercase snake_case string of at most 64 characters, typed so no other key passes for it | `ContentPublisherSpec.Key`, `ContentSourceSpec.ContentPublisherKey` | `Value`, `MaxLength`, `Pattern` |
| `IOrganization` | a legal entity, which can own other organizations | -- | `Key` (an `OrganizationKey`) |
| `IBrand` | the public name an organization carries | `ContentPublisher` | `Key`, `Name`, `Description`, `Logo`, `OrganizationKey` |
| `OrganizationSpec` | an organization a package declares in code | -- | `Key`, `Name` |
| `BrandSpec` | a brand a package declares in code | -- | `Key`, `Name`, `Description`, `Logo`, `OrganizationKey` |

- a brand's `Description` is a [`LocalizedText`](../be/packages/Abstractions/Foundation/Localization/localized-texts.md): its default text and its text in other languages; a plain string converts. A name is one string
- the test kit `WoD.Sdk.Beta.Be.Omd.Testing.ToExtract` (`packages/Testing`, [README](packages/Testing/README.md)) checks a declared organization or brand: `OrganizationSpecChecks`, `BrandSpecChecks`; `tests/Omd.Testing.Tests.Unit` pins them
- `StringKeys.IsValid<OrganizationKey>` of the kernel says whether a text is a key
- not packed: it ships as a package once its contracts settle
- a member lands once its relation is confirmed
- `OrganizationKey` has no conversion to or from `string`: write `new OrganizationKey("olx_uz")` and read `Value`; the wire form stays a plain string (the kernel's `StringKeyJsonConverter<OrganizationKey>`, which rejects any other JSON token); validators, not the constructor, check the pattern
- carries only what SCFD maps today; the rest waits in `## Later` (developer, 2026-12-11)

## Layer rules

`Directory.Build.targets` of this folder refuses a wrong reference before it resolves.

- OMD references no other layer's packages, Countries apart, and nothing of SCFD
- the contract takes the kernel and the Files abstractions, and of the pieces pending for the core the kernel ones
  (`WoD.Sdk.Beta.Be.Abstractions.ToExtract`: `IStringKey<TSelf>`, `StringKeys`, `StringKeyJsonConverter<TKey>`); one way,
  the core never references OMD
- the contract never takes the OMD test kit; the test kit takes the contract and the pending core test kit

## Later

- `IPerson` -- a person
- `IParty` -- a person or an organization, once persons exist
- `IFacility` -- a site an organization runs: a hospital, a store, a warehouse
- `IMembership` -- a person working at, directing or founding an organization
- an organization's legal identity -- `LegalName`, `LegalForm`, `RegistrationNumber?`, `Country` (`CountryType`) and their limits 256 / 128 / 64; dropped 2026-12-11 until a product needs it (developer), last built in `47a27dfc`
- an organization owning other organizations
