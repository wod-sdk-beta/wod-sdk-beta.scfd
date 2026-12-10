# WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions

The registry-neutral Sources contract used by registry libraries, readers and SCFD. It references
`WoW2.Sdk.Beta.Be.Abstractions` and `WoW2.Sdk.Beta.Be.Files.Abstractions` for shared file content.

| Namespace | Holds |
|---|---|
| `Collection` | `ISourceCollectionBroker` — one registry read on demand; `ISourceCollectionBroker<TRequest>` — what a product injects for one registry, by that registry's request; their requests, pages and errors. A failed read carries a `SourceFailure` (`SourceCollectionErrors.Failure`): `SourceFailureGroupType`, outcome, challenge kind, wait and evidence. Brokers never save |
| `Readers` | `ICaptureReader`, `ILinkAvailabilityReader` and their output: `Capture`, links, media, `DiscoveredUrl`, `FetchedDocument`, link observations; `SourceLabels` and `SourceCurrencies`, which normalize a stated label and read a stated currency |
| `Fetching` | `IPageFetcher`, `IFetchClientFactory`, transport and destination seams, `FetchRequest` / `FetchResponse`, `FetchOutcomeType`, `FetchResourceUsage`, `RobotsPolicyType`, `RequestPace` |
| `Challenges` | `IChallengeDetector` — a challenge, block or rate limit seen in place of content |
| `Rendering` | `IBrowserRenderer`, `RenderRequest` / `RenderResult`, `RenderNeedType` |
| `PostSourceCategories` | `Attributes/` — `CategoryRouteAttribute` (an external member's route), `ParentCategoryAttribute` (an internal member's parent), `ExternalCategoriesAttribute` (the external members an internal leaf merges); `PostSourceCategories<TExternal, TInternal>` — a registry's categories read from those attributes, with the routes, the tree, the map and the lookups; `PostSourceCategoryRef`, `CategoryLayerType` and `CategoryPaths` |
| `PostPublishers` | `Models/PostPublisherSpec` — a publisher declared in code; `PostPublisherConstants` — its bounds and key pattern |
| `PostSources` | `Models/PostSourceSpec` — a source's key, publisher key, name, type, URL and read method; `PostSourceConstants`; the `PostSourceType` and `PostSourceReadMethod` enums come from `WoW2.Sdk.Beta.Be.SocialMedia.Abstractions` |

The rules a publisher, a source or a category ref must pass are in `WoW2.Sdk.Beta.Be.Scfd.Sources.Validation`'s README; a
registry's categories are checked by its own unit tests (`engineering/development/source-categories.md`).

```bash
dotnet add package WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions --prerelease
```
