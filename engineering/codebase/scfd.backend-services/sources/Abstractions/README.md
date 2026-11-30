# WoW2.Sdk.Beta.Be.Sources.Abstractions

The registry-neutral Sources contract. A registry library and its readers reference this package; SCFD
(`WoW2.Sdk.Beta.Be.Harvest.*`) builds on it, and it references no SCFD package. It takes the kernel
`WoW2.Sdk.Beta.Be.Abstractions` alone.

| Namespace | Holds |
|---|---|
| `Readers` | `ICaptureReader`, `ILinkAvailabilityReader` and their output: `Capture`, links, media, `DiscoveredUrl`, `FetchedDocument`, link observations |
| `Fetching` | `IPageFetcher`, `IFetchClientFactory`, transport and destination seams, `FetchRequest` / `FetchResponse`, `FetchOutcome`, `FetchUsage`, `RobotsPolicy`, `RequestPace` |
| `Challenges` | `IChallengeDetector` — a challenge, block or rate limit seen in place of content |
| `Rendering` | `IBrowserRenderer`, `RenderRequest` / `RenderResult`, `RenderNeed` |
| `Categories` | `SourceCategoryNode`, `SourceCategoryTree` — a registry's category tree |

```bash
dotnet add package WoW2.Sdk.Beta.Be.Sources.Abstractions --prerelease
```
