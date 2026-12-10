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

## Collection

- a registry ships one broker per mode, keyed by its `SourceKey` (the broker's DI key); a product injects the key it needs,
  SCFD and the pipeline runner resolve any registry by key.
- `ISourceCollectionBroker<TRequest>` is what a product injects for one registry; only the implementation names the
  provider. Registered, it is the same instance as the registry's keyed `ISourceCollectionBroker`.
- a broker never saves: it returns what it read, and the caller stores it.
- every read obeys the registry's `robots.txt` and pace; a challenge, block or rate limit is a failure, never solved.
- `GetAllAsync`: supply a category of the registry or a URL on its host; leave deals empty to read every deal the category
  offers; for another page, pass the previous response's cursor with the same request.
- `GetByIdAsync`: supply an ad id the registry supports or a URL on its host.
- `SourceCollectionModeType`: `Static` is a direct, paced fetch; `BrowserRendered` a browser render behind the same host
  gate, read by the same reader; neither solves a challenge or keeps a session.

`SourceCollectionErrors.FromOutcome` maps a refused or failed read to the kernel's `AppError`, with the snake-case fetch
outcome as `code` and a `SourceFailure` under `failure` in its metadata:

| Outcome | `AppErrorType` | `code` |
|---|---|---|
| `Gone` | `NotFound` | `gone` |
| `RobotsDisallowed`, `Restricted`, `NotApproved` | `Forbidden` | the outcome |
| `Challenge`, `WaitingRoom`, `Blocked`, `RateLimited`, `LoginRequired` | `ExternalUnavailable`; only these keep the host's wait | the outcome |
| `RenderRequired`, `CapabilityUnavailable` | `ExternalUnavailable` | `render_required` |
| every other outcome | `ExternalUnavailable` | the outcome |
| a malformed request (`InvalidRequest`): both or neither of two exclusive fields, a category of another registry, a deal the category does not have | `Validation`, no `SourceFailure` | `invalid_request` |

## Fetching

- `FetchOutcomeType`: a challenge is never a parse failure and never a deletion; only `Gone` from an available source is
  an authoritative negative. A challenge, block or rate limit is recorded and backs the host off; nothing retries it through
  another route.
  - `DecodeError`: a content encoding other than `gzip`, `br` or none, or a corrupt encoded stream; a failed fetch, not a
    refusal, so the host is not paused.
- `IFetchClientFactory` creates direct clients from the host's own address, through core's safe outbound client, under
  SCFD's one configured user agent; there is no proxy, rotation or disguised client, and generic retries stay off.
- `FetchResponse.ResourceUsage` counts the transport attempts and bytes read, including robots and redirect hops; a cached
  body replay costs no bytes.
- `IPageFetcher.FetchAsync`: a pipeline gap overrides the configured host and reader delays; server pauses and delays
  still apply.
- `IFetchTransportLease.IsRobotsCachedByRoute`: a host's `robots.txt` read through the route is cached under (host,
  `RouteKey`) and reused by every later lease of it. True only for a fixed exit with no account session and no caller jar,
  where the rules do not depend on who holds the lease; the default is false, so a private route reads robots for each
  fetch.

## Readers, challenges and rendering

- `ICaptureReader`: generic family readers stay public in SCFD; named-source brokers compose them. A reader only parses; a
  broker does I/O only through `IPageFetcher`, `IFetchHostGate` or a collector, never through its own `HttpClient`.
  - `MissingFields` names the fields a source always has that a capture misses; a reader names none unless its source never
    publishes an item without them. The engine and the collectors fail a parse that misses one.
- `SourceLabels.Key` normalizes a label: trimmed, lowercased, single-spaced, `ё` as `е` and every apostrophe as `'`.
- `SourceCurrencies.Read` reads an ISO code from a code or a sign (`usd`, `$`, `сум`) and from the conventional units
  `у.е.` (also `у. е.`, `уе`, `y.e.`, `ue`, `uye`), which Tashkent listings use for US dollars; a trailing dot is ignored.
- `IChallengeDetector` only classifies; nothing solves, clears or routes around what it finds. A registry library adds
  its own detectors behind the generic one (`AddChallengeDetector` in `Sources.Collection`): the generic detector reads
  each response first, the added ones read, in the order added, a response it passed as content, and the first verdict wins.
- `IBrowserRenderer` is declared now and bound once the render companion exists. Each call renders in a fresh context and
  persists nothing; it is for content, never a way past a challenge, which is an outcome like any other. `RenderNeedType`
  answers a JavaScript shell, never a challenge, block or rate limit.

```bash
dotnet add package WoW2.Sdk.Beta.Be.Scfd.Sources.Abstractions --prerelease
```
