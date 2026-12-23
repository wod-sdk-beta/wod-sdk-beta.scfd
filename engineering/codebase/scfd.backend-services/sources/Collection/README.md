# WoD.Sdk.Beta.Be.Scfd.Collection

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
- References `WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions` (its seams), `WoD.Sdk.Beta.Be.Eca.Abstractions.ToExtract` and core; never an SCFD package.

## Fetching

- A request holds its host's lock from the pause check through the body it reads, redirects and robots included,
  so no two requests to a host overlap; the `IFetchHostRepository` lease holds the lock until it is disposed.
- A request that carries a `RequestPace` (a pipeline's own gap or parallel fetches) takes the paced path: it holds the
  lock only to check, read robots when they are due and reserve its start (`NextAllowedAt` + its gap), sends and reads
  outside the lock, and takes the lock again, briefly, to record the result. Each redirect hop repeats the three.
- The reserved start is the later of now and the host's `NextAllowedAt`, which moves on by the request's gap; it is
  saved before the lock goes, even when cancellation arrived while a robots file was read.
- A pipeline's own gap replaces the host's pace, the reader's gap and the fetch minimum; what a host or its robots
  demand and a delay a refusal raised above the minimum still bind. A `Crawl-delay`, a `Retry-After`, a pause and a
  delay a refusal raised bind both paths.
- After its wait a paced request takes the lock briefly to see whether a sibling that started earlier was refused: a
  refusal pauses the host for every request, including one already reserved. The fetch lane sees the host's pause,
  which every refusal sets; the engine's own lane pause follows from the refused item's result.
- A pause answers a request with the outcome that set it, for as long as the pause or a `Retry-After` lasts; an
  unreadable stored reason, comma-separated names included, reads as rate limited.
- A refusal, a `401` or `403` on `robots.txt`, an HTTP error, a network error, a sent request that waited at least half of
  `Timeout` for its reply or an oversize reply pauses the host under a brief lock. A start that is too far off (§ Slow
  hosts) and a reply our own wait left less time pause nothing. A shorter pause changes neither the end nor the reason of
  one that lasts longer.
- A reply that was read clears the host's failure state unless a pause is running that began after the request's
  start (a sibling's refusal, which a reply in flight never lifts), decays the delay a refusal raised, sets
  `Retry-After` and saves the validators; it never moves the next allowed time.
- Robots are cached in the host's durable state on a shared route, in the route's own slot (`RouteRobotsCache`) on a
  fixed exit that no session or credential changes (`IFetchTransportLease.IsRobotsCachedByRoute`), and for one fetch
  otherwise. A private route (`IsPrivate`) keeps none in the host's state, which another route or a session must not
  read. `RouteRobotsCache` is in memory, keyed by host and route key, so only a route's first fetch reads the file.
- A `robots.txt` is reused for `RobotsCacheDuration` and one gap of the request more: with a `Crawl-delay` as long as the
  cache, every start would otherwise go to `robots.txt` and none to a page.
- `InMemoryFetchHostRepository`: a restart reads robots again and starts each host at its minimum gap; the validators
  drop the oldest past `MaximumValidators`.
- `SourceFetchClientNames` registers two guarded, proxy-free clients over core's safe outbound transport with no
  automatic decompression; the second may stop reading early (a body prefix) and drains nothing when the response is
  disposed.

### Slow hosts

- A fetch waits for its host's next allowed start only while the reply keeps half of `Timeout`. A start
  `MaximumStartWait` (half of `Timeout`, 30 s by default) or more after the fetch began, the wait for the host's lock
  included, is refused at once: `FetchTimeout` with a `RetryAfter` of the wait. Nothing is sent for the page,
  `NextAllowedAt` stays where it is and the host is not paused, so requests that cannot be sent never push the others back.
- `RetryAfter` on a `FetchTimeout` always means that the page was not asked for: the next start is too far off, or the host
  is paused after a hang. A request that was sent and got no reply is a `FetchTimeout` without one.
- Ask again after that wait. When `robots.txt` was due, the refused fetch has read and kept it, so the next one reads the page.
- A fetch whose requests another fetch would have to repeat (a redirect was followed, or robots were read for this fetch
  alone) waits for its next start up to the whole `Timeout`. A later start ends it as a `FetchTimeout` without a wait: at
  such a pace the page cannot be read in one fetch, and asking again would only send the same requests.
- A `Crawl-delay` is obeyed as stated, up to one day (a longer one counts as one day). One longer than the deadline
  gives one request per delay: slowly, never faster, and never not at all.

### Host gate

- `IFetchHostGate` passes a read that is not a direct fetch, such as a browser render, through the fetch's own policy.
  Before the read: a running pause, `robots.txt`, the host's pace and its `Crawl-delay`. After it:
  challenge detection, the size limit and the refusal backoff that pauses the host.
- The request's cookies, response cache and prefix policy are ignored. The read is called at most once, only when the
  gate lets the page through, and throws `FetchTransportUnavailableException` when its capability is unavailable.
- `FetchHostGate` runs the read through the fetch handler: the handler gets a route whose client answers the page with
  the caller's read and passes every `robots.txt` request to the real route, so nothing in the policy is evaluated
  twice or copied.

## Decoding

- Every request asks for `gzip` and `br` and reads the raw stream: the resource usage counts the bytes on the wire,
  the size limit applies to the decoded bytes, and everything after the read sees the decoded body.
- `MeteredStream` counts every wire byte before any decoder sees it, whatever `Content-Encoding` the body used, and
  keeps the last eight bytes read, where a gzip stream holds its trailer.
- The runtime's decoders return what they have when a stream is cut short, which would store a partial page, so
  `ContentDecoder` checks the end itself: a Brotli stream must reach its last block (`BrotliDecodingStream`) and a
  gzip stream's trailer must hold the decoded length, with the runtime's own check of the gzip checksum. A gzip body of
  several members is a decode error.
- What a decoder leaves on the wire is drained, so every wire byte is metered and a pooled connection is reusable; a
  stream that goes on past the response limit is left for the connection's disposal.

## Collectors

- `StaticPageCollector` reads one page with a direct, paced fetch: route check, fetch, availability evidence, the
  reader, the shell check. It never runs a script and takes no browser; a page that is only a JavaScript shell ends as
  `RenderRequired`.
- `RenderedPageCollector`: route check, gate, render, the reader. The render passes robots, the host's pace and
  pauses first and the refusal backoff after, as a fetch does; the renderer gets no cookies, a challenge in the
  rendered page is an outcome, never solved, and a renderer failure is `CapabilityUnavailable`.
- Both take an absolute HTTP or HTTPS page URL without user credentials; the first compatible reader parses the
  response, and the URL supplies the default external key. Omit the destination policy to use the first registered
  reader that provides one.
- `PageReading` turns a fetched or rendered page into a `CollectedPage` through availability evidence, the reader, the
  required fields and the shell check; an ad page the reader refuses is gone when the availability evidence says it
  was removed. The reader's own reason is kept behind a fixed prefix, on one line and at most 300 characters, as
  SCFD's step broker keeps it.

## Registration

- `AddSourceCollection` registers proxy-free guarded clients, the in-memory host repository, the challenge detector
  chain, the host gate a render passes and the static page collector. A second call adds nothing but `configure`.
- A challenge detector the host registered first replaces the whole chain, the detectors added later included.
- `AddChallengeDetector<TDetector>()` adds a detector behind the generic one: the generic detector reads each response
  first, then the added detectors read, in the order added, a response it passed as content; the first verdict wins.
  Each is resolved as a singleton of its own type and asked once however often it is added.
- `AddChallengeDetector(Type)` takes a type known only at run time, such as a reader that also implements
  `IChallengeDetector`; a type that is not a concrete implementation throws `ArgumentException`.
- A detector only classifies a response as a challenge, block or rate limit, so the fetch backs the host off; nothing
  solves or routes around what it finds.

## Brokers

```csharp
services.AddSourceCollection(fetch => fetch.UserAgent = "Haven/1.0 (+https://example.org/bot)")
    .AddSourceCollectionBroker<TBroker>("olx_uz_website"); // TBroker: the registry's static or browser-rendered broker
```

- Registers the broker as one singleton: keyed `ISourceCollectionBroker` under the registry's key, in the enumerable of
  every broker, and as each `ISourceCollectionBroker<TRequest>` it implements.
- A product injects `ISourceCollectionBroker<TRequest>` for one registry; the first broker of a request type wins.
- A broker never saves: it returns what it read, and the caller stores it.
- A broker reads through a `SourceCollectionBroker` base. Derive from `StaticSourceCollectionBroker` (a direct, paced
  fetch, never a browser: name the key, hosts and readers, override the hooks the registry needs) or
  `BrowserRenderedSourceCollectionBroker` (only when the pages show their content through JavaScript alone); never
  derive from the base itself.
- By default a registry reads a catalog by URL and an ad by URL. A registry overrides `RoutesFor` for a category tree,
  `UrlForId` for ad ids, `Describe` for categories, and `ExternalKeyForUrl` when its reader tells a missing ad by its
  id. `Hosts`: every URL a request names or a page lists must be on one.
- `RoutesFor` gets a checked request (exactly one of a category or `Url`, a URL on its host); by default it returns the
  request's `Url` alone and a category fails validation. A registry with categories takes
  `SourceGetAllRequest<TExternal, TInternal>`, whose `ExternalCategory` or `InternalCategory` is the enum member itself,
  and resolves it through `CategoryRoutes<TExternal, TInternal>(request)`, over the kernel enum readers of those enums: an external member reads the routes of the live members it
  stands for now (`EnumRetirements.CurrentOf`: itself, or a retired one's live successors), an internal member every live route it covers
  (`EnumRouteMap.RoutesOf`). A request of another registry's enums, both members, or a value its enum does not define fails
  validation; a retired member with no live successor resolves to no route, which `GetAllAsync` reports as it reports
  every request with no catalog route. `Describe` returns `SourceCollectionItem<TExternal, TInternal>` to place an ad in
  the registry's members. `UrlForId` gets exactly
  one of `Id` or `Url`; by default it returns the `Url` and an `Id` fails validation.
- `ExternalKeyForUrl` gives the registry's ad id in an ad's URL; `GetByIdAsync` asks only for a request by URL, a
  request by id is keyed by that id, and an ad whose URL holds none is keyed by the URL. A reader that checks
  availability by ad id ends a missing ad without one as `Unrecognized`.
- The next page of a route is, by default, the first listing URL the reader found that is not the page itself. The
  cursor walks the pages of one route, then the next route; it is valid only with the request that produced it.
- `AddSourceCollectionBroker` adds nothing for a key registered twice. Each typed interface resolves to the same
  singleton as the key and is added only while the container has none for its request type, so the first broker of a
  request type wins and a later one stays reachable by its key. A browser-rendered broker also registers
  `RenderedPageCollector`, which needs an `IBrowserRenderer`: without one the container fails validation.

## Pipelines

```csharp
services.AddSourceCollection(fetch => fetch.UserAgent = "Haven/1.0 (+https://example.org/bot)")
    .AddPipeline<THandler>("olx-listings", pipeline => pipeline.Source = "olx_uz_website"); // THandler: the product's handler
```

- `AddPipeline` registers the options (code, then the section `Sources:Pipelines:{name}`), the handler (scoped, one
  per run), the in-memory checkpoint repository unless the host registered one, and the runner. The catalog request
  comes from code; the section can override the other options.
- A page limit is 1 to 1,000; an automatic run interval is at least one minute, or omitted for on-demand runs.
- A run starts at the first catalog page and walks up to its page limit; the handler receives each new or changed ad,
  and a failed detail read stays eligible on the next run. A run returns `NotFound` for an unknown pipeline or broker,
  `Conflict` while the pipeline already runs, `Validation` for invalid settings, or a catalog page's failure, whichever
  page it is; the counts of the pages before it are then not returned.
- The hosted service runs each pipeline that states an `Interval`, once at start and then every interval; with none
  stated it ends at once and runs nothing.
- `InMemorySourceCollectionCheckpointRepository` keeps the newest 65,536 checkpoints for the process, the oldest go
  first; a product that needs them across restarts registers its own repository before `AddPipeline`.
