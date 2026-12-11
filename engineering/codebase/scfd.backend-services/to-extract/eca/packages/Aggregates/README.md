# WoD.Sdk.Beta.Be.Eca.Aggregates

The registry-neutral ECA entities. They reference no ORM and no SCFD package; a store maps them to its own tables.
The package takes `WoD.Sdk.Beta.Be.Eca.Abstractions`, the kernel `WoD.Sdk.Beta.Be.Abstractions` and
`WoD.Sdk.Beta.Be.Data.Abstractions`. A consumer that only declares or reads takes `Eca.Abstractions` alone. `OrganizationKey` reaches the package through `Eca.Abstractions`.

| Namespace | Holds |
|---|---|
| `ContentPublishers.Entities` | `ContentPublisherEntity : IHasKey<OrganizationKey>` — a publisher whose channels or branches are its content sources; its key is an `OrganizationKey`, which a store maps to a text column with a value converter and `OrganizationKey.MaxLength` |
| `ContentSources.Entities` | `ContentSourceEntity` — a content source of a publisher: its platform, address and read method |
| `ContentSourceCategories.Entities` | `ContentSourceCategoryEntity` — one category of one source, external and internal layers in one table |

```bash
dotnet add package WoD.Sdk.Beta.Be.Eca.Aggregates --prerelease
```
