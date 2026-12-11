# Parties

*Last updated: 2026-12-11*

> Who acts in the real world -- persons, organizations and the brands they carry -- bound for the
> `wod-sdk-beta.parties` repository. Until it exists it lives here, shaped as that repository will be, and SCFD
> references it as a class library, never the other way.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `IParty` | a person or an organization | -- | `Key` |
| `IOrganization` | a legal entity, which can own other organizations | the operator behind OLX and Afisha | `LegalName`, `LegalForm`, `RegistrationNumber?`, `Country` |
| `IBrand` | the public name a person or an organization carries | `PostPublisher` | `Key`, `Name`, `Description`, `Logo` |

- references Countries only
- limits: `OrganizationConstants` -- the validation rules read them
- not packed: it ships as a package once its contracts settle
- a member lands once its relation is confirmed -- wow-two-ws `conventions/development/contract-first.md`
- the model behind it: [real-world model](../../../../architecture/real-world-model/real-world-model.md)

## Later

- `IPerson` -- a person
- `IFacility` -- a site an organization runs: a hospital, a store, a warehouse
- `IMembership` -- a person working at, directing or founding an organization
