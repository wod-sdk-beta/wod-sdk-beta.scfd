# WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions

The registry-neutral Sources contract. A registry library and its readers reference this package; SCFD
(`WoW2.Sdk.Beta.Be.Scfd.*`) builds on it, and it references no SCFD package. It takes the kernel
`WoW2.Sdk.Beta.Be.Abstractions` alone; the entities live in `WoW2.Sdk.Beta.Be.Scfd.Sources.Aggregates`, which references this
package.

| Namespace | Holds |
|---|---|
| `Collection` | `ISourceCollectionBroker` — one registry read on demand; `ISourceCollectionBroker<TRequest>` — what a product injects for one registry, by that registry's request; their requests, pages and errors. A failed read carries a `SourceFailure` (`SourceCollectionErrors.Failure`): `SourceFailureGroup`, outcome, challenge kind, wait and evidence. Brokers never save |
| `Readers` | `ICaptureReader`, `ILinkAvailabilityReader` and their output: `Capture`, links, media, `DiscoveredUrl`, `FetchedDocument`, link observations; `SourceLabels` and `SourceCurrencies`, which normalize a stated label and read a stated currency |
| `Fetching` | `IPageFetcher`, `IFetchClientFactory`, transport and destination seams, `FetchRequest` / `FetchResponse`, `FetchOutcome`, `FetchResourceUsage`, `RobotsPolicy`, `RequestPace` |
| `Challenges` | `IChallengeDetector` — a challenge, block or rate limit seen in place of content |
| `Rendering` | `IBrowserRenderer`, `RenderRequest` / `RenderResult`, `RenderNeed` |
| `Categories` | `SourceCategoryNode`, `SourceCategoryTree` — a registry's category tree |
| `Common` | `KeyConstants` — the one pattern of a stored key, lowercase snake_case; moves to the SDK kernel later |
| `PostPublishers` | `Models/PostPublisherSpec` — a publisher declared in code, its one-line description required; `PostPublisherConstants` — its bounds and key pattern |

```bash
dotnet add package WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions --prerelease
```
