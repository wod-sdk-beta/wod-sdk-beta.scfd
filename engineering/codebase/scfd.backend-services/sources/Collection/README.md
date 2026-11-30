# WoW2.Sdk.Beta.Be.Sources.Collection

The registry-neutral, store-less collection edge of the Sources family: direct fetching that obeys `robots.txt`, paces
each host, decodes `gzip` and `br`, meters the bytes on the wire and reports a challenge, block or rate limit as an
outcome, never solved.

```csharp
services.AddSourceCollection(fetch => fetch.UserAgent = "Haven/1.0 (+https://example.org/bot)");
// or bind the section Sources:Fetch over the code's values:
services.AddSourceCollection(configuration, fetch => fetch.UserAgent = "Haven/1.0 (+https://example.org/bot)");
```

- Registers `IPageFetcher`, `IFetchClientFactory`, the direct `IFetchTransportFactory`, the `IChallengeDetector` chain
  and `IFetchHostStore` → `InMemoryFetchHostStore`; a service the host registered first wins.
- The chain asks the generic detector first, then each detector a registry library adds with
  `services.AddChallengeDetector<TDetector>()`, in the order added; the first verdict wins, and nothing solves what it finds.
- `InMemoryFetchHostStore` keeps pacing, pauses and robots per host for the process and the newest 1,024 response
  validators. A host that runs several workers or must survive restarts plugs its own `IFetchHostStore`.
- References `WoW2.Sdk.Beta.Be.Sources.Abstractions` and core; never an SCFD package.
