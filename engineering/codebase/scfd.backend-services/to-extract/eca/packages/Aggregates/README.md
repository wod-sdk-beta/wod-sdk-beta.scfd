# WoD.Sdk.Beta.Be.Eca.Aggregates.ToExtract

The registry-neutral ECA entities. They reference no ORM and no SCFD package; a store maps them to its own tables.
The package takes `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`, the kernel `WoD.Sdk.Beta.Be.Abstractions` and
`WoD.Sdk.Beta.Be.Data.Abstractions`. A consumer that only declares or reads takes `Eca.Abstractions` alone. `OrganizationKey` reaches the package through `Eca.Abstractions`.

| Namespace | Holds |
|---|---|
| `ContentPublishers.Entities` | `ContentPublisherEntity : IHasKey<OrganizationKey>` — a publisher whose channels or branches are its content sources; its key is an `OrganizationKey`, which a store maps to a text column with a value converter and `OrganizationKey.MaxLength` |
| `ContentSources.Entities` | `ContentSourceEntity` — a content source of a publisher: its platform (`PlatformInstanceType`; `Other` is any website), address (a `Uri`, in the absolute form the spec validator enforces) and read method (`ContentSourceReadMethod`) |
| `ContentSourceCategories.Entities` | `ContentSourceCategoryEntity` — the abstract root of one row per external category of a source (`Id`, `ContentSourceKey`, `Route`, the audit times), and `ContentSourceCategoryEntity<TExternal>`, its sealed generic closed per source over the source's external enum, which owns `External` (stored by its name in snake_case, such as `real_estate_apartments_long_term_rent`); one row per (`ContentSourceKey`, `External`), the member being the row's identity and the route its current address, built by `new ContentSourceCategoryEntity<TExternal>(source, external)` from `EnumRoutes<TExternal>`, no internal category stored, and no class per source |

```bash
dotnet add package WoD.Sdk.Beta.Be.Eca.Aggregates.ToExtract --prerelease
```
