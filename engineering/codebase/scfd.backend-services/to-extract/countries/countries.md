# Countries

*Last updated: 2026-12-11*

> The states and territories ISO 3166 lists, bound for the `wod-sdk-beta.countries` repository. Until it exists it
> lives here, shaped as that repository will be, and SCFD references it as a class library, never the other way.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `ICountry` | a state or territory as ISO 3166 lists it | an organization's country | none yet |
| `CountryType` | the ISO 3166-1 list as reference data, codes in `CountryCodes` attributes; stored by name | an organization's country | 249 |

- references no other layer
- parked: no SCFD user since the organization's legal identity moved to Parties `## Later` (2026-12-11); Parties no longer references it
- `Countries.Tests.Unit` checks every member carries its codes
- not packed: it ships as a package once its contracts settle
- the model behind it: [real-world model](../../../../architecture/real-world-model/real-world-model.md)
- names, the naming rule and ISO references: [package README](packages/Abstractions/README.md#names)

## Later

- borders, population and regions, served by the countries API
