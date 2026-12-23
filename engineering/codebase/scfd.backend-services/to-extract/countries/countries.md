# Countries

*Last updated: 2026-12-11*

> The states and territories ISO 3166 lists, bound for the `wod-sdk-beta.countries` repository. Until it exists it
> lives here, shaped as that repository will be; no SCFD project references it.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `ICountry` | a state or territory as ISO 3166 lists it | -- | none yet |
| `CountryType` | the ISO 3166-1 list as reference data, codes in `CountryCodes` attributes; stored by name | -- | 249 |

- references no other layer
- parked: no SCFD user, as an organization's legal identity waits in OMD's `## Later` (`omd/omd.md`); OMD does not reference it
- `Countries.Tests.Unit` checks every member carries its codes
- not packed: it ships as a package once its contracts settle
- the model behind it: [real-world model](../../../../architecture/real-world-model/real-world-model.md)
- names, the naming rule and ISO references: [package README](packages/Abstractions/README.md#names)

## Later

- borders, population and regions, served by the countries API
