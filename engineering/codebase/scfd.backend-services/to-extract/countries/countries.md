# Countries

*Last updated: 2026-12-29*

> The states and territories ISO 3166 lists, bound for the `wod-sdk-beta.countries` repository. Until it exists it
> lives here, shaped as that repository will be; no SCFD project references it.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `ICountry` | a state or territory as ISO 3166 lists it | -- | none yet |
| `CountryType` | the ISO 3166-1 list as reference data, codes in `CountryCodes` attributes; stored by name | -- | 249 |

- references no other layer
- parked: no SCFD user, as an organization's legal identity waits among OMD's later pieces; OMD does not reference it
- `Countries.Tests.Unit` checks every member carries its codes
- not packed: it ships as a package once its contracts settle
- names, the naming rule and ISO references: [package README](packages/Abstractions/README.md#names)

## Layer rules

`Directory.Build.targets` of this folder refuses a wrong reference before it resolves: a countries project references the
SDK and countries' own projects only, never another layer and never SCFD.

## Later

- borders, population and regions, served by the countries API
