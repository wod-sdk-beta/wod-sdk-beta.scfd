# WoW2.Sdk.Beta.Be.Scfd.Collection

The registry-neutral, store-less collection edge of the Sources family: direct fetching that obeys `robots.txt`, paces
each host, decodes `gzip` and `br`, meters the bytes on the wire and reports a challenge, block or rate limit as an
outcome, never solved.

```csharp
services.AddSourceCollection(fetch => fetch.UserAgent = "Haven/1.0 (+https://example.org/bot)");
// or bind the section Sources:Fetch over the code's values:
services.AddSourceCollection(configuration, fetch => fetch.UserAgent = "Haven/1.0 (+https://example.org/bot)");
```

- Registers `IPageFetcher`, `IFetchClientFactory`, the direct `IFetchTransportFactory`, the `IChallengeDetector` chain
  and `IFetchHostRepository` → `InMemoryFetchHostRepository`; a service the host registered first wins.
- The chain asks the generic detector first, then each detector a registry library adds with
  `services.AddChallengeDetector<TDetector>()`, in the order added; the first verdict wins, and nothing solves what it finds.
- `InMemoryFetchHostRepository` keeps pacing, pauses and robots per host for the process and the newest 1,024 response
  validators. A host that runs several workers or must survive restarts plugs its own `IFetchHostRepository`.
- Both page collectors fail a read whose capture misses a field its source always has (`ICaptureReader.MissingFields`);
  a caller that parses on its own gets the same check from `ReadWithRequiredFieldsAsync`.
- References `WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions` and core; never an SCFD package.

## Brokers

```csharp
services.AddSourceCollection(fetch => fetch.UserAgent = "Haven/1.0 (+https://example.org/bot)")
    .AddSourceCollectionBroker<TBroker>("olx_uz_website"); // TBroker: the registry's static or browser-rendered broker
```

- Registers the broker as one singleton: keyed `ISourceCollectionBroker` under the registry's key, in the enumerable of
  every broker, and as each `ISourceCollectionBroker<TRequest>` it implements.
- A product injects `ISourceCollectionBroker<TRequest>` for one registry; the first broker of a request type wins.
- A broker never saves: it returns what it read, and the caller stores it.
