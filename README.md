# WoD SCFD

SCFD (Source Collection and Feed Delivery) collects posts and records from websites and social channels. It normalizes
and deduplicates records, checks source links, exposes search and delivers updates to subscribers. Products use it for
work such as Ocharo's event discovery and Haven's rental listings. [Brand and integration names](product/brand/brand.md)

Sourcing serves the subscribing products' internal use only, and every item credits its source by the external link to
the original (events-integration #50).

## Sources

| Source | Collection |
|---|---|
| Websites | Pages, sitemaps, structured data, RSS/Atom, ICS and dedicated publisher or marketplace readers |
| Telegram | Public channel previews and their dated messages |
| Instagram | Media from configured publisher profiles through Meta Business Discovery |

See [Source inventory](engineering/sources.md) for named website readers, publisher accounts and catalog references.

## Artifacts

Package publishing is paused (developer, 2026-12-11): the publish workflow runs only by hand, so no push or tag publishes a
package.

| Artifact | Registry | Line · tag | Install |
|---|---|---|---|
| `WoD.Sdk.Beta.Be.Scfd.Domain` — provider-free domain types | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Domain --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Abstractions` — the contract | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Abstractions --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Module` — Form 1, in process | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Module --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Client` — Forms 2 and 3, over HTTP | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Client --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Testing` — fake and conformance suite | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Testing --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Hosting` — shared HTTP hosting, machine access and database startup | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Hosting --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions` — publisher and source models, source status and collection policies | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates` — entities, repository contracts and validators for publishers, sources, settings and categories | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Sources.Olx` — OLX Uzbekistan: collection broker, capture reader, URL rules and category tree | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Sources.Olx --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions` — the Collection contract: broker, reader, fetch, challenge and render seams | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Collection.Abstractions --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Collection` — paced, robots-aware fetching | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Collection --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Collection.Testing` — Collection fakes and conformance suite | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Collection.Testing --prerelease` |
| `WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions` — post query constants: the page limits and the overview window | GitHub Packages | `11.y.z-beta` · `be-v*` | `dotnet add package WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions --prerelease` |
| `@wod-sdk-beta/fe-scfd` — contract mirror, registry client, admin panels | npm | `0.0.z` · `fe-v*` | `pnpm add @wod-sdk-beta/fe-scfd` |
| `harvest` service image — engine, API and source readers | GHCR | `X.Y.Z` · `v*` | `ghcr.io/wod-sdk-beta/wod-sdk-beta.scfd/harvest`, deployed by Wheelhouse |

- A product consuming the NuGet family pins it with one `ScfdSdkVersion` property beside `BackendSdkVersion`.
- The readers under `sources/` (`ScfdAdapters.*`) are not packages; they ship only inside the image.

## Forms

```csharp
// Form 1 — in process, over the product's own PostgreSQL (UTF-8, pg_trgm); boot creates, checks and migrates it
services.AddScfd().Configure(options => options.ConnectionString = "...");
services.AddFilesClient(options => { /* BaseAddress, and ApiKey or Identity */ }); // publisher logos; boot requires it
services.AddScfdFetching();
services.AddScfdReaders().BindGenericReaders(ContentSourceReadMethod.Feed); // the read methods the generic readers serve
services.AddScfdExtraction();
services.AddScfdPosts();
services.AddScfdPostSearch();
services.AddScfdDelivery();
services.AddScfdEngine();
services.AddScfdWorker(); // explicit opt-in to background schedules
await app.Services.MigrateScfdOnStartupAsync();

// Forms 2 and 3 use an SCFD service with an API key or a client-credentials token.
services.AddScfdClient(options =>
{
    options.BaseAddress = new Uri("https://scfd.example.com/");
    options.ApiKey = "hv_…";
});
// AddScfdClient registers IRegistrationBroker and IContentSourceDirectoryBroker.
services.AddScfdDataClient(); // IPostBroker and IDeliveryBroker
services.AddScfdRunClient();  // IRunBroker
```

The registration extensions live in `Module.Capabilities`, `Module.Readers`, `Module.Extraction`, `Module.Posts`,
`Module.Search`, `Module.Delivery`, `Module.Engine`, `Client.Delivery` and `Client.Runs`, under `WoD.Sdk.Beta.Be.Scfd`.

The separate [real-estate search API](engineering/codebase/scfd.backend-services/packages/Module/Search/search.md)
uses `AddScfdRealEstateClient` and `IRealEstateSearchBroker` for its category routes.

## Collection

Readers collect source evidence, and optional model passes tag and extract structured records. Captures are immutable,
posts preserve field provenance, and subscriber delivery uses resumable pull. The API manages sources, pipelines, runs
and subscriptions and exposes posts and host health.

Fetching uses the host's own connection, a transparent SCFD user agent, `robots.txt`, per-host pacing and
conditional requests. Challenges, blocks and rate limits become recorded outcomes and persistent pauses. Proxy/IP,
supplied account-session, CAPTCHA and Instagram integrations ship in the image and stay disabled until explicitly
configured; a configured route keeps the same robots, pacing, redirect and refusal policies.

`GET /api/content-sources/{contentSourceId}/capabilities` describes the installed reader, supported operations, local readiness and
saved scope schema under the source's tenant visibility rules; only display-safe metadata crosses
`IContentSourceConfigurationProvider`.

Pipelines store a starting URL with search filters, query overrides and per-kind cadence. Interval, cron, adaptive
and manual modes support IANA timezones and optional active-hour windows. Disabled schedules stay manual-only.
`PUT api/pipelines/{id}` replaces the name, complete scope and schedule list and keeps the pipeline's identity,
lifecycle, step overrides, schedule IDs and run history, and its limits unless the body sends new ones; queued runs
keep their frozen scope.

Ocharo's sources are provisioned explicitly: `POST /api/ocharo/content-sources/setup` or the host verb
`ocharo setup --publisher <id>` creates or reuses the tenant, pipelines and filtered `wod.event.v1`
subscriptions over the sources the host's startup sync stored, schedules off unless asked. [Provisioning](engineering/deployment/deployment.md#provisioning-ocharo-on-a-target)

## Layout

```
product/                 ← the capability: spec, state, flows, brand (no code)
engineering/             ← the how: architecture (contract, package registry), planning, deployment, research, scripts
└── codebase/
    ├── scfd.backend-services/       ← packages/ · delivery/ (NuGet) · sources/ (Sources, Collection NuGet; readers, image only)
    │                                  to-extract/ (packages bound for other repos) · service/ · tests/ · tools/
    └── scfd.frontend-services/      ← packages/fe-scfd (npm) · standalone demo
```

## Run it (dev)

```bash
# Detached local stack: PostgreSQL and Scfd.Api on http://127.0.0.1:8397. First copy .env.example to .env
# beside it and fill the database password, an operator key (hv_ + 32 letters and digits) and SCFD_FILES_URL, the
# Files service compose does not start without.
cd engineering/deployment && docker compose up -d --build --wait

# Source host from an IDE shell (the https launch profile sets LOCAL_SETTINGS=true, so appsettings.Local.json applies:
# DatabaseSettings:ConnectionString, Scfd:Operator:ApiKey and Scfd:Assets:Files:BaseAddress); https://localhost:8400
cd engineering/codebase/scfd.backend-services && dotnet run --project service/Scfd.Api --launch-profile https
```

`pnpm dev:demo` in the frontend workspace opens a standalone demo with synthetic pipelines; `pnpm dev:http` with
`VITE_API_TARGET` points the console at a local API. [Machine access and deployment](engineering/deployment/deployment.md)

## Test it

```bash
# Backend: engine tiers (unit, architecture, integration, E2E, conformance, migrations) and source tiers (ScfdAdapters unit and
# integration, ScfdSources E2E); the database tiers run postgres:19-alpine in Testcontainers (Docker).
cd engineering/codebase/scfd.backend-services && dotnet test Scfd.BackendServices.slnx

# Tool scripts (the OLX live check and the backend test runner): offline tests
cd engineering/codebase/scfd.backend-services && python3 -m unittest discover -s tools/tests

# Frontend: lint, tests (builds fe-scfd first), production build, packed-consumer check
cd engineering/codebase/scfd.frontend-services && pnpm lint && pnpm test && pnpm build && pnpm check:package

# Release scripts: the tag version logic
bash engineering/scripts/test-next-version.sh
```

## Pointers

- Capability spec: `product/product.md` · state and decisions: `product/context.md`
- Contract: `engineering/architecture/contract.md` · packages: `engineering/architecture/package-registry.md`
- Releases: `engineering/scripts/scripts.md` · deployment: `engineering/deployment/deployment.md`
- Source and provider evidence: `engineering/research/research.md`
- Plan: `engineering/planning/backlog.md` · active version: newest `engineering/planning/version-track/v{X.Y}/`
- Conventions: `wod-ws/conventions/development/repo/structure/domain-structure.md`
