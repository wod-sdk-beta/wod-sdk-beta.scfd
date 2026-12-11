# WoD.Sdk.Beta.Be.Eca.Abstractions

The registry-neutral ECA (External Content Access) contract used by registry libraries, readers and SCFD: content publishers, content sources and
source category trees. It references `WoD.Sdk.Beta.Be.Abstractions`, `WoD.Sdk.Beta.Be.Files.Abstractions` for shared
file content and `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` for a source's type and read method, `WoD.Sdk.Beta.Be.Omd.Abstractions` for `OrganizationKey` and `WoD.Sdk.Beta.Be.Ore.Urls` for the URL helpers. It knows nothing of
collection: the broker, reader, fetch, challenge and render seams live in SCFD's Collection family, after this one.

| Namespace | Holds |
|---|---|
| `ContentSourceCategories` | `Attributes/` — `ContentSourceCategoryRouteAttribute` (an external member's route), `ContentSourceCategoryParentAttribute` (an internal member's parent), `ContentSourceCategoryExternalsAttribute` (the external members an internal leaf merges); `Registries/ContentSourceCategoryRegistry<TExternal, TInternal>` — a registry's categories read from those attributes, with the routes, the tree, the map and the lookups, every map frozen at the end of the constructor (`Routes`, `Parents` and `Mappings` are `FrozenDictionary`, so their enumeration order is not the declaration order); `Models/ContentSourceCategoryRefModel` — a sealed record of a source key, a layer and a category key; `Enums/ContentSourceCategoryLayerType`; `Parsers/ContentSourceCategoryPathParser`, which reads addresses through `UrlParts` of `Ore.Urls` |
| `ContentPublishers` | `Models/ContentPublisherSpec` — a publisher declared in code, keyed by an `OrganizationKey`; `ContentPublisherConstants` — its name, description and logo bounds; the key's bounds are `OrganizationKey.MaxLength` and `Pattern` |
| `ContentSources` | `Models/ContentSourceKey` — a source's key, a record struct over a string (`Value`, `MaxLength` 64, `Pattern`, `IsValid`) with `ContentSourceKeyJsonConverter`; `Models/ContentSourceSpec` — a source's key, publisher key (an `OrganizationKey`), name, type, URL and read method; `ContentSourceConstants` — its name and URL bounds; the `PostSourceType` and `PostSourceReadMethod` enums come from `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` |

The rules a publisher, a source or a category ref must pass are in `WoD.Sdk.Beta.Be.Eca.Validation`'s README; a
registry's categories are checked by its own unit tests (`engineering/development/source-categories.md`).

```bash
dotnet add package WoD.Sdk.Beta.Be.Eca.Abstractions --prerelease
```
