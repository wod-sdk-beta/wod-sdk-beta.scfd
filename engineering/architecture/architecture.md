# SCFD architecture

*Last updated: 2026-12-29*

One contract, two registrations, one deployed host that composes the module with the source readers, and the engine
lanes inside the module.

- [Real-world model](real-world-model/real-world-model.md): parties, platforms, accounts and posts, and how SCFD's names map onto them.

```
product Domain / Application ──► Abstractions (contract: registry broker, step and capability seams, envelope)
Abstractions ──► Domain (shared search business types) · sources/Collection.Abstractions (capability seams)
product composition root ──► Module (Form 1)  or  Client (Forms 2/3)
service/Scfd.Api ──► Hosting ──► Module ──► PostgreSQL (schema scfd, migration set scfd)
                           ──► sources/Module ──► Ocharo: Afisha, Anons, Caex, Craftfair, Uzexpocentre, Telegram
                                              ──► Marketplace: OLX and the other listing sites (package-registry § Source readers)
                           ──► sources/Integrations (opt-in: leased routes, supplied sessions, solver client)
service/Scfd.RealEstate.Api ──► Hosting ──► Module (listing search, a separate process; not deployed yet)
Client ──HTTP + token or X-Api-Key──► service/Scfd.Api
```

| Form | Registration | Store owner |
|---|---|---|
| 1 · library | `services.AddScfd()` + `MigrateScfdOnStartupAsync()` | the consumer's PostgreSQL |
| 2 · self-hosted | `services.AddScfdClient(…)` + an SCFD service container the consumer runs | the consumer's container |
| 3 · provided | `services.AddScfdClient(…)` | the central instance |

| Project | Responsibility |
|---|---|
| `packages/Domain` | provider-free search ranking and date enums shared by the SDK and host |
| `packages/Abstractions` | the contract — `IRegistrationBroker`, the step-broker seams, `wod.post.v1`, delivery types, the subject reads `ISubjectsBroker`; no DI, options or I/O |
| `packages/Module` | Form 1: the store (own keyed Npgsql data source), the migration set and boot self-test, the registry broker, the API key store; folders `Persistence/` · `Store/` · `ApiKeys/` · `Migrations/` · `Registration/` · `ApiOperations/` · `Capabilities/` · `Engine/` · `Readers/` · `Extraction/` · `Posts/` · `Delivery/` · `Sources/` · `Catalog/` · `Search/` · `Tagging/` · `PostExtraction/` · `Subjects/` · `Reprocessing/` · `Budget/` · `ContentPackages/` · `ContentPublishers/` · `ContentSourceCategories/` · `Validators/` |
| `packages/Client` | Forms 2/3 over the service's HTTP API, authenticated by a service token or an API key |
| `packages/Hosting` | shared ASP.NET startup, access policies, wire models and HTTP controllers |
| `packages/Testing` | registry, run, post, delivery and subject-read fakes and their shared conformance suites |
| `packages/SourceCollection.{Abstractions,Aggregates}` | the publisher and source models, their entities, repository interfaces and row validators |
| `sources/Olx` | the OLX collection broker, capture reader, URL rules and categories, over the Collection packages |
| `sources/{Collection.Abstractions,Collection,Collection.Testing}` | the Collection packages: the seams and captures, the fetching and collection brokers, the fakes and conformance suite |
| `sources/{Source}` | one adapter and capture reader per named source (17; the list: `package-registry.md` § Source readers) over `Abstractions`, most with AngleSharp; a reader only parses; a broker does I/O only through `IPageFetcher`, `IFetchHostGate` or a collector, never through its own HttpClient |
| `sources/Instagram` · `sources/Integrations` | opt-in Business Discovery client; proxy/IP lease, supplied-session and 2Captcha clients; disabled by default |
| `sources/Module` | composition over `packages/Module`: the Ocharo registry, provisioner and `ocharo-fashion-v1` and `ocharo-relevance-v1` filters; the marketplace sites and their profiles |
| `service/Scfd.Api` | the deployable host and composition root for the generic and source-specific API, with the operational CLI entry points |
| `service/Scfd.RealEstate.Api` | the listing search host over the SCFD database (Hosting and AI); not in the image |
| `service/Scfd.Domain` | host-owned source asset and media rule models |
| `service/Scfd.Application` | private host messages and ports for source media |
| `service/Scfd.Infrastructure` | private host handlers, matching advisor and source media worker |
| `service/Scfd.Persistence` | PostgreSQL repositories for the source image queue and image policy |
| `fe-scfd` | the TypeScript contract mirror, registry and console clients (`./kit`), reusable management screens (`./admin`) |
| `apps/web` | the console: one route per page, composing `fe-scfd/admin`; `pnpm dev:demo` serves it with synthetic data |

- Lanes run in parallel on disjoint folders; the schema in the SQL migrations is their shared seam, and each lane's lead
  doc names the contract seam it implements and the tables it owns. The source readers add no schema.
- Fetching defaults to direct HTTP in `sources/Collection` over core `Http/Safety`, with SCFD's host repository in
  `Module/Capabilities/`. An explicit
  `IFetchTransportFactory` supplies a request-local route lease for configured proxy/session integrations. Pacing,
  robots and same-origin redirects still run; unavailable routes fail closed. Routed traffic disables shared
  response caching; a fixed proxy route reads each host's robots once and reuses its connections. Every fetch asks for
  `gzip` and `br` and meters wire bytes. Challenges, blocks and rate limits remain outcomes that back off the host.
- Generic readers use AngleSharp and bounded XML/JSON parsers; extraction runs without model services. The Layer 1
  `post-tags` pass (`Tagging/`) calls the shared AI runner through the AI contract only, when the host composes the AI
  module, and writes its tags back through the post's resolve. Layer 2 extraction (`PostExtraction/`) calls it the
  same way for the (subject type, domain) pairs its demand gate wants and stores evidence-checked answers beside the
  post; a done event answer also gives the post its format type and an estimated date
  (`packages/Module/PostExtraction/post-extraction.md`). The subject layer (`Subjects/`) reads those answers and binds
  each post, with a role, to one event (editions, cadence, a predicted next run) or one listing (offers across authors
  and sites), asking a model about an event's identity only where the host composes an `IEventMatchAdvisor`.
  Every subject change appends to the subject change feed (`scfd.subject_events`) in the same transaction;
  `ISubjectsBroker` reads subjects, their years, posts and calendar and pages that feed on the pull cursor's rules,
  beside the post feed and apart from subscription delivery. Captures and conditional-response replay bodies stay in
  PostgreSQL; Files holds publisher logos and copied source images.
- Hosting explicitly composes all engine lanes and opts into the worker. A library consumer can register the
  brokers without starting background work. `Scfd:Worker:Enabled=false` disables the service's worker.

## Source host

- HTTP controllers map wire parameters and their caller to typed mediator requests. The SCFD module handles generic
  operations, the named-source module handles marketplace and Ocharo operations, and the host infrastructure handles
  media and processing. Host infrastructure depends on application ports, with repository implementations bound in
  the API composition root.

- `Scfd.Api` runs Hosting's startup, migrations and API, then registers the sources after the generic
  readers. `AddScfdWebBroker<TAdapter,TReader>` binds each named adapter to its source and to the generic web step engine, which
  reads that adapter's pages with its own reader alone: a page the reader cannot read gets no generic fallback. A
  reader only parses; a broker does I/O only through `IPageFetcher`, `IFetchHostGate` or a collector, never through its
  own HttpClient. No reader executes page scripts.
- `Scfd:Sources:Audience` picks the composition: `internal` (default) adds the sources (Afisha and OLX in this release),
  provider settings and the Ocharo and marketplace routes; `public` hosts the generic engine and API only.
- `OcharoContentSourceProvisioner` is an explicit scoped operation: it creates or reuses a tenant,
  pipelines and filtered subscriptions over the sources the host's startup sync accepted, and refuses a source whose
  package the host does not load. Setup calls serialize within one process, so multiple replicas need one
  setup-owning host. Store conflicts stay visible and a partial setup can be retried.
- `IDeliveryPostFilter` is a host seam. `OcharoFashionFilter` requires an event plus multilingual subject or
  opportunity evidence. An unknown or throwing predicate fails closed for new candidates; raw captures and post
  lifecycle history survive.
- `AddScfdIntegrations` replaces `IFetchTransportFactory` only when configured. A lease holds the HTTP client, its
  exact origin, cookie jar and IP/account reservation. Provider clients receive no source authentication. Session
  exclusivity is per process, so one session must not be enabled in several hosts. The backend SDK validates proxy
  endpoints and opens guarded sockets.
- The 2Captcha client is injectable and bounded; it never resubmits or applies a solved token to an arbitrary page.
  No named source's challenge protocol is implemented.
- Named adapters implement `IContentSourceConfigurationProvider`: labels, scope schemas and local readiness travel through
  the authorized source-capabilities API; parser and provider implementations and credential values do not.
  Instagram, on a host that composes it, reports configuration-required while its connection is disabled or incomplete.

## service/Scfd.Api

- The host serves the console the image builds into `wwwroot`: its files before routing and authentication, `index.html`
  for every other unmatched route so a deep link reloads, and a JSON `404` for an unmatched `/api` route, never the page.
  Without a built console a page route answers `404`.
- The console shows a post's images from the source's own host while SCFD's copy is pending, so no embedder policy blocks
  them.
- The host verbs' lead docs, beside their code in `service/Scfd.Api/`:
  [sources](../codebase/scfd.backend-services/service/Scfd.Api/Sources/sources.md),
  [pipelines](../codebase/scfd.backend-services/service/Scfd.Api/Pipelines/pipelines.md),
  [post-tags](../codebase/scfd.backend-services/service/Scfd.Api/Tagging/tagging.md),
  [subjects](../codebase/scfd.backend-services/service/Scfd.Api/Subjects/subjects.md) and
  [subscriptions](../codebase/scfd.backend-services/service/Scfd.Api/Subscriptions/subscriptions.md).

## service/Scfd.RealEstate.Api

- With search AI on, the host applies and checks the `ai` migration set as the owner's instance, never its own, so the
  schema has one owner and either host may create it first on one database; the owner is `Scfd.Api`, the deployed host,
  whose `migrate` step and every internal local boot apply the set.
- The owner instance is the SDK's default: `Migrations:OwnerInstance` when set, else `Scfd.Api@{DEPLOY_ENVIRONMENT}`,
  `@local` when not deployed.
