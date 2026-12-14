# OMD -- Organization Master Data

*Last updated: 2026-12-13*

> OMD holds organization data and where organizations publish (developer, 2026-12-12) -- organizations and
> the brands they carry -- bound for the `wod-sdk-beta.omd` repository (the name OMD was chosen "for now"; backlog
> § Engine). Until it exists it lives here, shaped as that repository will be, and SCFD references it as a class
> library, never the other way. It was the Parties package (its own folder under `to-extract`) before 2026-12-12.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `OrganizationKey` | an organization's key: a lowercase snake_case string of at most 64 characters, typed so no other key passes for it | `ContentPublisherSpec.Key`, `ContentSourceSpec.ContentPublisherKey` | `Value`, `MaxLength`, `Pattern`, `IsValid` |
| `IOrganization` | a legal entity, which can own other organizations | -- | `Key` (an `OrganizationKey`) |
| `IBrand` | the public name an organization carries | `ContentPublisher` | `Key`, `Name`, `Description`, `Logo`, `OrganizationKey` |
| `OrganizationSpec` | an organization a package declares in code | -- | `Key`, `Name` |
| `BrandSpec` | a brand a package declares in code | -- | `Key`, `Name`, `Description`, `Logo`, `OrganizationKey` |

- references no other layer; of the core it takes the kernel's pieces only, the staged ones among them (`WoD.Sdk.Beta.Be.Abstractions.ToExtract`, a project reference: the typed string key pieces `IStringKey<TSelf>`, `StringKeys.IsValid<TKey>` and `StringKeyJsonConverter<TKey>`; one way, core never references OMD, `CheckOmdIsolation`)
- not packed: it ships as a package once its contracts settle
- a member lands once its relation is confirmed -- wod-ws `conventions/development/contract-first.md`
- `OrganizationKey` has no conversion to or from `string`: write `new OrganizationKey("olx_uz")` and read `Value`; the wire form stays a plain string (the kernel's `StringKeyJsonConverter<OrganizationKey>`, which rejects any other JSON token); validators, not the constructor, check the pattern
- carries only what SCFD maps today; the rest waits in `## Later` (developer, 2026-12-11)
- the model behind it: [real-world model](../../../../architecture/real-world-model/real-world-model.md)

## Later

- `IPerson` -- a person
- `IParty` -- a person or an organization, once persons exist (backlog § Engine)
- `IFacility` -- a site an organization runs: a hospital, a store, a warehouse
- `IMembership` -- a person working at, directing or founding an organization
- an organization's legal identity -- `LegalName`, `LegalForm`, `RegistrationNumber?`, `Country` (`CountryType`) and their limits 256 / 128 / 64; dropped 2026-12-11 until a product needs it (developer), last built in `47a27dfc`
- an organization owning other organizations
