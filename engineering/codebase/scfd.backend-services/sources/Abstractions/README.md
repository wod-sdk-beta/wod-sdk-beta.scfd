# WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions

The registry-neutral Sources contract used by registry libraries, readers and SCFD: post publishers, post sources and
source category trees. It references `WoW2.Sdk.Beta.Be.Abstractions`, `WoW2.Sdk.Beta.Be.Files.Abstractions` for shared
file content and `WoW2.Sdk.Beta.Be.SocialMedia.Abstractions` for a source's type and read method. It knows nothing of
collection: the broker, reader, fetch, challenge and render seams are in `WoW2.Sdk.Beta.Be.Scfd.Collection.Abstractions`.

| Namespace | Holds |
|---|---|
| `PostSourceCategories` | `Attributes/` — `PostSourceCategoryRouteAttribute` (an external member's route), `PostSourceParentCategoryAttribute` (an internal member's parent), `PostSourceExternalCategoriesAttribute` (the external members an internal leaf merges); `Registries/PostSourceCategoryRegistry<TExternal, TInternal>` — a registry's categories read from those attributes, with the routes, the tree, the map and the lookups; `Models/PostSourceCategoryRefModel`; `Enums/PostSourceCategoryLayerType`; `Parsers/PostSourceCategoryPathParser` |
| `PostPublishers` | `Models/PostPublisherSpec` — a publisher declared in code; `PostPublisherConstants` — its bounds and key pattern |
| `PostSources` | `Models/PostSourceSpec` — a source's key, publisher key, name, type, URL and read method; `PostSourceConstants`; the `PostSourceType` and `PostSourceReadMethod` enums come from `WoW2.Sdk.Beta.Be.SocialMedia.Abstractions` |

The rules a publisher, a source or a category ref must pass are in `WoW2.Sdk.Beta.Be.Scfd.Sources.Validation`'s README; a
registry's categories are checked by its own unit tests (`engineering/development/source-categories.md`).

```bash
dotnet add package WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions --prerelease
```
