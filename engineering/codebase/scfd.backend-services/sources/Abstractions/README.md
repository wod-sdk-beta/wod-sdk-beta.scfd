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
| `Categories` | `ExternalCategorySpec`, `ExternalCategoryTreeSpec`, `ExternalCategoryTree` — a registry's category tree; its validators are in `Sources.Validation` |
| `PostPublishers` | `Models/PostPublisherSpec` — a publisher declared in code, its one-line description required; `PostPublisherConstants` — its bounds and key pattern |
| `PostSources` | `Models/PostSourceSpec`, its `PostSourceType` and `PostSourceReadMethod` enums and `PostSourceSpecConstants` — a registry source's key, publisher key, name, type, URL, read method and render flag; `PostSourceFamily` and `PostSourcePosture` are the stored legacy values |

```bash
dotnet add package WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions --prerelease
```
