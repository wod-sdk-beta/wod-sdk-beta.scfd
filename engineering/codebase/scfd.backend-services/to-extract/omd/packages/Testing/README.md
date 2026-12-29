# WoD.Sdk.Beta.Be.Omd.Testing.ToExtract

The OMD test kit: the checks of the organization and brand specifications a package declares. It references the OMD contract
(`WoD.Sdk.Beta.Be.Omd.Abstractions.ToExtract`) and the pending core test kit (`WoD.Sdk.Beta.Be.Testing.ToExtract`, its
`TextChecks`). It is not packed yet. Lead doc: [omd.md](../../omd.md).

| Namespace | Holds |
|---|---|
| `Testing.Organizations` | `OrganizationSpecChecks.SpecValid` |
| `Testing.Brands` | `BrandSpecChecks.SpecValid` |

## Spec checks

`SpecValid` returns one failure per broken member, as `{Member}: {message}`; an empty list passes. A package's tests run it
over every spec it declares, so a bad spec fails there and a store keeps the declared value as it is.

| Organization member | Rule |
|---|---|
| `Key` | an `OrganizationKey`: lowercase snake_case, at most `OrganizationKey.MaxLength` |
| `Name` | at most `OrganizationConstants.MaxNameLength`, no surrounding whitespace |

| Brand member | Rule |
|---|---|
| `Key` | lowercase snake_case, at most `BrandConstants.MaxKeyLength` |
| `Name`, `Description` | at most `MaxNameLength` and `MaxDescriptionLength`, no surrounding whitespace; the description in each of its languages |
| `OrganizationKey` | an `OrganizationKey`, checked as the organization's `Key` is |
| `Logo` | an SVG (`LogoContentType`) of 1 to `MaxLogoSizeBytes` bytes; the content is not parsed |
