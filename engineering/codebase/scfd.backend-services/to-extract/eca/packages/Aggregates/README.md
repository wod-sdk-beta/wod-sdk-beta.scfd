# WoD.Sdk.Beta.Be.Eca.Aggregates.ToExtract

ECA entities and repository contracts are independent of the store. A consumer maps them to its own tables.
The package takes `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract`, the kernel `WoD.Sdk.Beta.Be.Abstractions` and
`WoD.Sdk.Beta.Be.Data.Abstractions`. A consumer that only declares or reads takes `Eca.Abstractions` alone. `OrganizationKey` reaches the package through `Eca.Abstractions`.

| Namespace | Holds |
|---|---|
| `ContentPublishers.Entities` | `ContentPublisherEntity : IHasKey<OrganizationKey>` — a publisher whose channels or branches are its content sources; its key is an `OrganizationKey`, which a store maps to a text column with a value converter and `OrganizationKey.MaxLength` |
| `ContentSources.Entities` | `ContentSourceEntity` — a content source of a publisher: its platform (`PlatformInstanceType`; `Other` is any website), address (a `Uri`, in the absolute form the spec validator enforces) and read method (`ContentSourceReadMethod`) |
| `ContentSourceCategories.Entities` | `ContentSourceCategoryEntity` — the abstract root of one row per external category of a source (`Id`, `ContentSourceId`, `ContentSourceKey`, `Route`, the audit times), and `ContentSourceCategoryEntity<TExternal>`, its sealed generic closed per source over the source's external enum, which owns `External` (stored by its name in snake_case, such as `real_estate_apartments_long_term_rent`); one row per (`ContentSourceKey`, `External`), the member being the row's identity and the route its current address, built by `new ContentSourceCategoryEntity<TExternal>(source, external)` from `EnumRoutes<TExternal>`, no internal category stored, and no class per source |

## Repository contracts

The three repositories expose reads and creation. They have no delete operation. Deregistering a publisher or
source keeps its row. Retired category members keep their IDs when their routes change.

| Repository | Stable fields besides ID and creation time | Allowed updates |
|---|---|---|
| `IContentPublisherRepository` | Organization key | Name, description, logo file and registration |
| `IContentSourceRepository` | Source key, publisher ID and key, platform and URL | Name, read method and registration |
| `IContentSourceCategoryRepository` | Source ID and key, external member | Current route through `UpdateRangeAsync` |

The entity handed to an update is a detached proposal. A different stored identity fails validation.
Source lists by publisher and category lists by source sort by creation time and then ID.

```bash
dotnet add package WoD.Sdk.Beta.Be.Eca.Aggregates.ToExtract --prerelease
```
