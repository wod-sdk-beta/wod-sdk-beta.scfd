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

Every request to a host, by whichever route (`PageFetcher`, a client of `IFetchClientFactory`, `FetchHostGate`), goes
through `SourceFetchHandler`, which sends nothing that has not taken the host's turn:

- **Turn.** Under the host's lock (an `IFetchHostRepository` lease) a request starts only when the host is not paused
  and its `NextAllowedAt` has come; taking the turn moves `NextAllowedAt` to that start plus the gap and saves it before
  anything is sent. No start is reserved ahead: a request whose turn has not come lets the lock go, sleeps until
  `NextAllowedAt` and asks again, so one that waited behind the lock can never use a start that has passed.
- **Gap.** The largest of the request's gap (`MinDelay`, the host's pace and the fetch minimum; a pipeline's own
  `RequestPace.Gap` replaces these three), a delay a refusal raised and the `Crawl-delay` (as stated, up to one day).
  A `robots.txt` request takes a turn like a page, and its answer moves `NextAllowedAt` to its reply plus the gap it
  taught, so the first page keeps the `Crawl-delay` as well.
- **Lock.** Never held while waiting for a turn. A request without a `RequestPace` is sent under it and counts its gap
  from its reply, so such requests never overlap; one with a `RequestPace` is sent outside it, so parallel fetches
  overlap in flight and still start a gap apart. Every reply and every failure is recorded under the lock, and a request
  sent under it records its failure before it lets go, so nothing that waits goes out in between. An
  `IFetchHostRepository` waits for the lock until the caller's token ends, with no timeout of its own.
- **Not asked.** A fetch waits for a turn up to `MaximumStartWait` (half of `Timeout`) after it arrived. A turn further
  off, a host paused after a hang, or a deadline that ended before anything was sent ends as `FetchTimeout` with
  `IsDeferred` and a `RetryAfter` of at least the fetch minimum: the page did not fail, and a turn that is too far off
  leaves the host's state as it was. Every other `FetchTimeout` is a failed read: a page without a reply names no
  wait, a `robots.txt` without a reply names the pause it set.
- **Budget.** A `FetchRequest.MaxRequests` stops the fetch before the request that would pass it, `robots.txt` and redirects
  included; none is sent past it. The read ends deferred, after what it sent, and the host's state keeps the robots it read.
- **Who waits.** Only a deferred read is waited for, by the owner of the loop, within its own limits and its
  cancellation: the engine requeues the item, `SourceCollectionPipelines` waits and asks again, the asset worker
  requeues the copy and goes on from the icon it had reached. So a host whose `robots.txt` never answers uses up its
  attempts as any silent host does.
- **Committed.** A fetch that sent what the next fetch would have to send again (the page, whose redirect it follows,
  or robots its route keeps for one fetch only) waits for its turn up to the whole `Timeout`; a turn beyond that ends
  as `FetchTimeout` without a wait, since asking again would only repeat the same requests. A fetch that also read
  robots a cache keeps is deferred instead: the next one has less to send.
- **Deadline.** `Timeout` runs on the fetch's clock from its arrival through lock, waits, robots and reply. Only the
  record of a request sent outside the lock outlasts it: it waits for the lock at most another `Timeout`, so a refusal is
  not lost. A host whose `Scfd:Fetch:Timeout` is longer than a step may run is refused at startup.
- **Robots.** One answer per origin (scheme, host, port), the redirect a read has reached included, so the next fetch
  goes on from that hop: in the host's durable state on a shared route, in `RouteRobotsCache` (memory, by host and
  route key) on a fixed exit (`IFetchTransportLease.IsRobotsCachedByRoute`), and for one fetch on a private route or
  with credentials. An answer lasts `RobotsCacheDuration` plus one gap, a `401` or `403` answer `RefusalBackoff` and a
  `5xx` answer five minutes. An origin without an answer is read before its page: not read never means allowed. A `401`
  or `403` disallows everything and pauses, and its refusal names that pause as `RetryAfter`; a rule on a path stops that
  path alone and names no wait; a `5xx` pauses. A redirect is followed within the host and its route, and
  one that leaves them ends the read and is forgotten.
- **Retry-After.** Counts on every answer. On a refusal or an error it is the least the pause lasts; on a redirect or any
  `robots.txt` answer it holds back the host's next request: within the fetch's deadline as its next start, beyond it
  as a pause.
- **Robots refusals.** A detector's verdict that pauses a host does so on a robots answer too; a `Blocked` one on a `401`
  or `403` is left to the robots rule above, and a verdict about a page alone, such as a gate, leaves the answer its rules.
- **Sign-in pages.** A redirect within the host to its sign-in page (a path such as `/login`, or a password field under a
  title that asks to sign in) is a login wall, not a page; it pauses the host also when robots or the source's routes keep that
  page unread. A title that only names an entrance or its price ("вход свободный", "kirish bepul") is a page's own.
- **Pauses.** `HostPauseRules` holds what pauses the host and for how long, for this handler and SCFD's engine. A refusal, an
  HTTP or network error, an oversize reply and a reply awaited for half of `Timeout` pause the host under the lock; a status
  that rejects one request's form (`405`, `413`, `415`, `428`, `431`) ends that read alone. A refusal told by its status or
  headers pauses, with its `Retry-After`, even when its body is too large, cut off or cannot be decoded, and so does a `5xx`
  with a `Retry-After`. A pause answers every request with the outcome and the kind of check that set it (an unreadable stored reason reads as rate
  limited; a store that keeps no `PauseChallengeType` still names a waiting room and a login wall) until
  it or a `Retry-After` ends. A shorter pause never shortens a longer one. A reply that was read clears the failure
  state unless a pause began after its start, decays a raised delay and saves validators.

Beside the model:

- `SourceFetchHandler` is the sequence of one fetch: take the turn, let the lock go for a paced request, send, take the lock
  back, record, release. Only `HostTurnService` takes, saves and gives back the lock; it waits for the turn, with
  `RobotsTxtService` reading `robots.txt` and judging the page under that lock. `FetchRouteClient` sends one request and reads
  its reply within the limits, `HostReplyService` records what the reply means, and `HostPacingPolicy` holds the gap, the wait
  and the pause a request leaves in the host's state.
- `InMemoryFetchHostRepository`: a restart reads robots again and starts each host at its minimum gap; the validators
  drop the oldest past `MaximumValidators`.
- `SourceFetchClientNames` registers two guarded, proxy-free clients over core's safe outbound transport with no
  automatic decompression; the second may stop reading early (a body prefix) and drains nothing when the response is
  disposed.

### Host gate

- `IFetchHostGate` passes a read that is not a direct fetch, such as a browser render, through the fetch's own policy.
  Before the read: a running pause, `robots.txt`, the host's pace and its `Crawl-delay`. After it:
  challenge detection over the address the read ended at, the size limit and the refusal backoff that pauses the host.
- The request's cookies, response cache and prefix policy are ignored. The read is called at most once, only when the
  gate lets the page through, and throws `FetchTransportUnavailableException` when its capability is unavailable.
- `FetchHostGate` runs the read through the fetch handler: the handler gets a route whose client answers the page with
  the caller's read and passes the requests the handler marks as robots requests, redirects included, to the real
  route, so nothing in the policy is evaluated twice or copied.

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
- On a `2xx` page the generic detector takes an interstitial or login phrase for a wall only with the phrase in the
  title, the wall's form (`challenge-form`, a password field) or a page under 2048 characters; a phrase that refuses the
  country or region likewise, and at any length on a `403` or `451`.
- A `2xx` page that is only an age or consent gate is `UnexpectedContent`, so no reader stores its words; what makes a
  page one is in `engineering/architecture/blockers/blockers.md`.
- `AddChallengeDetector<TDetector>()` adds a detector behind the generic one: the generic detector reads each response
  first, then the added detectors read, in the order added, a response it passed as content; the first verdict wins.
  Each is resolved as a singleton of its own type and asked once however often it is added.
- `AddChallengeDetector(Type)` takes a type known only at run time, such as a reader that also implements
  `IChallengeDetector`; a type that is not a concrete implementation throws `ArgumentException`.
- A detector only classifies a response; `HostPauseRules` says whether that outcome backs the host off, and nothing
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
  and a failed detail read stays eligible on the next run. A read its host was not asked for yet (§ Fetching, not asked)
  is waited for and asked again, until the run is cancelled; any other timeout fails. A run returns `NotFound` for an unknown pipeline or broker,
  `Conflict` while the pipeline already runs, `Validation` for invalid settings, or a catalog page's failure, whichever
  page it is; the counts of the pages before it are then not returned.
- The hosted service runs each pipeline that states an `Interval`, once at start and then every interval; with none
  stated it ends at once and runs nothing.
- `InMemorySourceCollectionCheckpointRepository` keeps the newest 65,536 checkpoints for the process, the oldest go
  first; a product that needs them across restarts registers its own repository before `AddPipeline`.
