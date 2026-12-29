# codebase/

The code lives in `scfd.backend-services/` (.NET) and `scfd.frontend-services/` (Vue).

## Backend

- `Scfd.BackendServices.slnx` groups `Packages/` (by family: `Scfd`, `Registries` for the source readers, `Collection`,
  `Delivery`, `SourceCollection`), `Services/`, `ToExtract/` and `Tools/`; a family's tests sit in its `Tests/` folder.
- `delivery/Abstractions` (`WoD.Sdk.Beta.Be.Scfd.Delivery.Abstractions`) opens the Delivery family: the post query
  limits a feed or an overview read shares (`engineering/development/sources-family.md` § Delivery family).
- `packages/` holds the NuGet family `WoD.Sdk.Beta.Be.Scfd.*` (which packages and what each is for:
  [package registry](../architecture/package-registry.md#all-projects)). `Abstractions` is laid out by concept:
  `Registration`, `Tenants`, `Sources`, `ContentPublishers`, `Pipelines`, `Steps`, `Extraction`, `Posts`, `Runs`, `Delivery`,
  `Subjects`, `Search`; the fetching, challenge, rendering and reader seams live in `sources/Collection.Abstractions` as
  `WoD.Sdk.Beta.Be.Scfd.Collection.{Fetching,Challenges,Rendering,Readers}`. `Module`'s schema is
  `Migrations/NNN-name/{Apply,Rollback}.sql`. `Directory.Build.props` makes them packable by path; the core pin in
  `Directory.Packages.props` is their floor.
- `Module`: `Persistence/` (the context and the registry rows), `Store/` (the boot self-test), `Registration/` (the broker and
  its rules), `ApiKeys/` (the key store core's scheme reads), and the lane folders `Capabilities/`, `Engine/`, `Readers/`,
  `Extraction/`, `Posts/`, `Delivery/`, `ContentPackages/`, `ContentPublishers/` and `ContentSourceCategories/` (the startup
  sync), `Sources/` (source and settings rows, their sync, what a host may run, and the console's read side), `Media/` (the copying of
  post images and site icons to Files), `Tagging/` (the
  Layer 1 `post-tags` pass over the shared AI contract and the IAB 3.1 taxonomy), `PostExtraction/` (Layer 2 `extract-event` and
  `extract-listing`, the demand gate and the evidence check `rental-terms@2` shares), `Subjects/` (the subject layer: events
  with occurrences, cadence and prediction, listings with offers, relations, unsure flags, merge and split; the reads
  `ISubjectsBroker` and the subject change feed), `Reprocessing/` (operator re-runs of the AI passes, their status and eval sets
  from stored posts), `Budget/` (SCFD's settings and texts for the AI spend guard), `Catalog/` (which registered sources the instance
  turns on), `Search/` (post search and the SCFD reads) and `ApiOperations/` (the mediator handlers behind the HTTP API), each
  with its lead doc (`Store/` and `ApiKeys/` are named in `Persistence/persistence.md`, which also says a lane's raw-SQL read
  shapes sit in its `ReadProjections/` folder beside the repository, and that `Subjects/Entities/` holds the subject, occurrence
  and subject event entities, which EF does not map). `Client/Subjects/`, `Hosting/Subjects/` and `Testing/Subjects/` hold the
  subject reads' HTTP form, routes, fake and conformance suite.
- [ECA](scfd.backend-services/to-extract/eca/eca.md) supplies `Domain`, `Abstractions`, `Testing` and the social media
  contracts. [SourceCollection.Abstractions](scfd.backend-services/packages/SourceCollection.Abstractions/README.md)
  exposes public read models. [SourceCollection.Aggregates](scfd.backend-services/packages/SourceCollection.Aggregates/README.md)
  owns entities, their validators and repository interfaces. `packages/Validation` holds the request validators the module and the
  fakes share ([request validation](scfd.backend-services/packages/Abstractions/Errors/validation.md)). [Module](scfd.backend-services/packages/Module/ContentPackages/content-packages.md)
  provides the PostgreSQL implementations and startup sync.
- [AI](scfd.backend-services/to-extract/ai/ai.md) stages the spend guard and the answer repair bound for the AI repository.
- [Shared backend packages](scfd.backend-services/to-extract/be/be.md) stage kernel, data, runtime and testing code
  for extraction into the backend SDK, including the range write contracts.
- `sources/` holds the packable OLX source `Olx` (`WoD.Sdk.Beta.Be.Scfd.Sources.Olx`) and the Collection family `Collection.Abstractions`, `Collection` and `Collection.Testing`
  (`WoD.Sdk.Beta.Be.Scfd.Collection[.*]`; `engineering/development/sources-family.md`), the 17 named source readers
  `sources/{Source}` (the list: `engineering/architecture/package-registry.md` § Source readers), the opt-in
  `Instagram` and `Integrations` clients, and `Module` (the Ocharo registry `Ocharo/ocharo-event-sources.json`,
  provisioner and filter; `Marketplace/` for the marketplace sites). The readers, the clients and `Module` are not
  packable: `Directory.Build.props` gives them XML docs and warnings as errors, and they ship only inside the image.
  Each reader folder's lead doc holds the source's reading rules.
- `service/Scfd.Api` is the deployed host: Hosting's startup and controllers, the sources, the Ocharo and
  marketplace controllers and the host verbs (`ocharo`, `marketplace`, `rental-terms`, `post-tags`, `extract`, `subjects`, `processing`,
  `sources`, `pipelines`, `subscriptions`, `assets`; their shared option reading in `Configurations/VerbArguments.cs`); it serves the console
  from `wwwroot` on the same origin as `/api`. It is the only deployed host, and the E2E and Conformance tiers boot it; Hosting owns the store boot, API controllers, scoped machine access and local development
  keys under `Registration/Access/`.
- `service/Scfd.RealEstate.Api` runs listing search as a separate process over the SCFD database (Hosting and AI);
  it is in neither the Dockerfile nor `deploy.yml` (`packages/Module/Search/search.md`).
- Tests include `Scfd.Tests.Unit` (package logic and content syncs), `Scfd.Tests.Architecture` (Module entities and
  the EF model), `Eca.Tests.Architecture` (contract and test kit isolation), `Scfd.Collection.Tests.Architecture` (Collection and OLX
  rules), `Integration` (the module over PostgreSQL: rows, self-test, key
  store, partitions, the post-tags and extraction passes on the real AI runner with `ScriptedAiModelCaller`, subject
  resolution, reads and the change feed over scripted extraction rows), `E2E` (`Scfd.Api` in
  process: boot and refusal, access, the wire, the subject routes, `/health`, the descriptor's dev check), `Conformance`
  (one suite per broker against module, client and fake), `Migrations` (the module's SQL set and the be sdk migration lint over all of it).
  `ScfdAdapters.Tests.Unit` (readers against source fixtures, fake providers, the registry),
  `ScfdAdapters.Tests.Integration` (the Afisha, OLX, Telegram, Instagram, catalog, setup and rental terms pipelines over
  PostgreSQL) and `ScfdSources.Tests.E2E` (the same `Scfd.Api` with its sources: setup authority, capability metadata, the
  `ocharo`, `rental-terms`, `post-tags`, `extract` and `subjects` verbs, the console on `/` beside `/api`). Collection has
  `Scfd.Collection.Tests.Unit`; the to-extract projects have their own tiers under `to-extract/{target}/tests`
  (`Architecture` also holds the enum naming rule; `be/tests` holds the build analyzers' cases). The database tiers run
  `postgres:19-alpine` in Testcontainers through the staged `PostgresServer` (`to-extract/be/packages/Testing`) and `tests/Shared/ContentSourcePostgres.cs`
  — one server per test assembly, a fresh database per fixture — so they need Docker. Run them with
  `dotnet test Scfd.BackendServices.slnx`; fixtures and fake providers make no live request.
- `tools/verify-olx-live.py`: a separately requested, bounded capture against a local source host (default
  `https://localhost:8400`); `--ca-file` trusts its development certificate, API redirects are refused and the
  operator key stays out of evidence and errors. Offline tests: `python3 -m unittest discover -s tools/tests`.

## Tests

The tiers are in § Backend; below are the facts a test name or a one-line summary cannot carry.

### Backend checks

- The [image workflow](../../.github/workflows/publish-docker-image.yml) runs five independent backend jobs.
  Unit builds the solution and runs unit and architecture tests. Integration and Migrations each have a job.
  Adapters run with Conformance. The two E2E projects share the hosts job.
- From `scfd.backend-services/`, run `python3 tools/run-backend-tests.py tests/Scfd.Tests.E2E tests/ScfdSources.Tests.E2E`
  to reproduce the hosts job. Keep `engineering/deployment/deploy.yml` in the checkout for host filtering.
- The [runner](scfd.backend-services/tools/run-backend-tests.py) restores and builds once per job. It runs each selected
  project with `--no-build` and a five-minute hang timeout, then fails the job if any suite failed, skipped a test,
  aborted, passed no tests or produced an incomplete report. Each invocation has its own directory under `TestResults/`.
  GitHub summaries show timings, totals and the failed and skipped method names. TRX files and hang dumps stay
  on the runner.

### Shared helpers and database tiers

- [`PostgresServer`](scfd.backend-services/to-extract/be/packages/Testing/Containers/Postgres/PostgresServer.cs): one throwaway server per test assembly, a fresh database per fixture, so suites run in
  parallel and never share rows by accident; the container outlives the fixtures and the Testcontainers reaper removes it
  with the test process; every tier that needs a database references it.
- `PostgresServer.CreateDatabaseAsync(prefix, encoding)` creates a database with an explicit encoding and the C locale, such
  as `SQL_ASCII`; `NewDatabase(prefix)` only names one that does not exist yet, and SCFD's boot creates it.
- [ScfdTestDatabase.CreateMigratedAsync](scfd.backend-services/tests/Shared/ScfdTestDatabase.cs) migrates one template per
  assembly on first use. Integration, adapter and source fixtures that need the current schema clone it, run normal
  startup checks and seed their own data. Close only the fixture's connection pool during cleanup.
- Use a fresh database for creation, encoding, migration, rollback and schema ownership tests. `ModuleHost.CreateAsync()`
  starts with a missing database. `ModuleHost.StartAsync()` starts with a migrated clone.
- Append each migration label to [ScfdTestMigrations.Names](scfd.backend-services/tests/Shared/ScfdTestMigrations.cs)
  and update `Tables` when the schema changes. Cold startup and the migration suite check both lists independently
  of the production migration registry. Derive rollbacks from the same ordered labels.
- PostgreSQL's snapshot horizon spans the cluster: a feed or pull shows an event only once no older transaction of the
  server is open, which another parallel test's transaction may be, so a concurrent test can briefly hide a committed event.
  - Tests that read a feed wait for it: `SectionImpliedTagsTests` pulls for up to five seconds, and
    the Conformance pull helpers wait up to five seconds for the expected events, the subject
    feed's head up to thirty.
  - Keep `Delivery/PostDeliveryCollection` serialized. A deliberately open transaction affects even separate databases
    on the same server.
- `tests/Shared/ContentSourceDeclarations.cs`: `ContentSourceDeclarations.Declarer(registry)` reaches a registry's test seeding
  the way the test kit's suites do.
  - The fake seeds for itself (`IContentSourceDeclarer`); `ModuleSourceDeclarer` writes the module's store through the
    startup sync's publisher and source services, gives a new source the settings the case states, and makes it eligible
    on its host.
  - `HostSourceDeclarer` seeds through an in-process service host, one scope per call; the host's module writes for it.
- `Engine/ScfdWorkerTests` helpers: the wait helper waits in real time; a worker clock passed in lets one poll interval pass
  for each check that finds the work undone, so no claim waits on a poll that stands still.
  - The fake clock counts the timers it hands out, one per wait on the worker's poll interval; the scope counter counts one
    scope per tick and one per claim.
- `Engine/EngineIsolationTests` plays the generic site adapter's enumerate step as a capture that resumes after a rate limit:
  each claim takes the next answer.
  - A real 429 sends a request and reports its status; a gated answer is the host cooldown refusing before any request, as
    the request gate reports it.

### E2E and Conformance tiers

- `Scfd.Tests.E2E` `EndpointAuthorizationTests` checks every endpoint both hosts map: the status, console-access and health
  routes let an anonymous caller in, every other route answers 401 without a key; the tier's own `api/_test` probe is not
  part of a host.
  - Routes the core SDK's API defaults map with `AllowAnonymous` outside that allowlist: the OpenAPI document (served in
    full without a key), `.well-known`, the API's JSON 404 and the console's fallback; they wait for the security lane's
    decision; an entry is dropped once it is made, and none is added without one.
- `HostVerbGuardTests`: a first word that names no verb exits 2 with the verb list and builds no host; `help` lists the
  verbs. A setting such as `--urls=http://127.0.0.1:0` or no argument starts the host. A bare `urls=...` exits 2
  before boot. A host verb's store error exits 1 with one line, and so does every sub-command on an empty or older store,
  writing nothing (`EarlierStoreTests` for an earlier release's). `ServiceVerbGuardTests`, beside the staged guard, checks
  the other endings: a timeout exits 1, a cancelled verb 130.
- `RequestSizeLimitTests` boots Kestrel because the in-memory test server enforces no body limit; `POST api/posts/captures`
  declares no limit yet, so it has no case.
  - Kestrel refuses an over-limit body with 413, but the API's error handler answers 500 Unexpected until core maps
    `BadHttpRequestException` to its status; a removed or raised limit lets the body reach the action, which answers its
    usual status, so the case turns red.
  - The usual answer to a body at the limit: both source queries bind the padding to a query of defaults
    (`ContentSourcePostQuery` and `ContentSourceProcessedQuery` have no required member, and the SDK's wire options ignore an
    unknown property) and the unknown source is `RegistrationErrors.ContentSourceNotFound`, a 404
    (`ContentSourceOverviewRequestHandler`); the listing import is refused with 400 by `[ApiController]` on
    `MarketplaceController` before the action, since `MarketplaceListingImport`'s non-nullable `ExternalId`, `Url` and
    `Title` are absent.
- `ScfdApiFixture` settings go in as host configuration, so the host's composition reads them while it builds; the host
  boots on the first client.
  - `EverySource` registers the sources the deployed host leaves out: the host registers Afisha's and OLX's websites only, a
    test registers every other reader, Instagram and every source's registered sets; a null configuration leaves Instagram's
    settings unvalidated.
- `StrictEnumInputEndpointTests`: a comma-combined or numeric value for an enum without `[Flags]` is refused with 400 in a
  body and in a query, nothing is stored, and a single name still binds.
- `IdentityConsoleTests` starts at the validated-principal boundary: `SignInAsync` uses the actual BFF cookie events,
  PostgreSQL session repository, protection and CSRF; no production route or authentication bypass is added.
- `ApiSurfaceTests`: an unmatched API route answers the API's own status, never the console's page; the console's routes and
  fallback are `ScfdSources.Tests.E2E` `ConsoleHostingTests`.
- `ScfdSources.Tests.E2E` `ConsoleHostingTests`: every client route falls back to its `index.html` so a deep link reloads;
  `/api`, reserved paths and missing files never answer the page; the web root holds a stand-in bundle, as the image's
  console stage writes one.
- `Scfd.Tests.Conformance` `ServiceFixture`: by default the host runs in process (`WebApplicationFactory`) over a fresh
  PostgreSQL database; with `CONFORMANCE_BASE_URL` and `CONFORMANCE_API_KEY` set the client calls that running host or image
  on the real clock. The in-process operator key is a test value, never a deployed one.
  - A running host or image holds only the sources its packages sync and no route seeds one, so a case that seeds a source
    through `IContentSourceDeclarer` raises `ImageRunSkipException` and is reported skipped.
  - xunit 2 has no skip from inside a running case, so `SkippingTestFramework`'s executor sink turns that one failure into a
    skip, and the framework otherwise runs the cases as xunit does.
  - Subjects are seeded straight into the host's database, so `SubjectClientFixture` never targets a running image.
- Conformance seed writers leave rows as the product does:
  - `ProcessedAnswerSeedWriter` writes a `scfd.post_tags` row and, when seeded, a `scfd.post_extractions` row whose answer has
    the use case's own shape, both keyed by the post's current title-and-text hash.
  - `SubjectSeedWriter` writes the subject, its occurrences, its relations and the creation events of its change feed
    through the subject layer's own writers.
  - The discovery seed holds the queued discoveries, the failed ones (the first parked, as the eighth failure leaves it) and
    one captured and one gone that no count includes.

### Source tiers

- `ScfdSources.Tests.E2E` `PipelinesVerbTests`: the `pipelines` verb queues, lists and cancels runs, pauses and resumes a
  pipeline, lists the host lanes' pauses, sets a host's reading pace and one schedule's interval, cron or switch, sets how
  many failed runs turn a pipeline's schedules off and reads a pipeline, on the deployed host's own services with no operator
  token; its Post Preview Capture and Post FollowUp Capture kinds walk a whole catalog; `unpause-host` lifts a host's pause.
  - An enabled Post FollowUp Capture stage would conflict with the capture schedule, so the schedule-edit fixture adds a
    disabled one.
  - A capture run plans no Post Content Processing item, so a test copies it as a Post Content Processing run with one queued
    item in the process lane; the claim judges the run's kind and only claimable items, so finished capture items hold
    nothing and the host's pause holds no item left.
- `ContentSourceAssetsTests` declares a source by family: `instagram` an Instagram account, `site` a sitemap-read website,
  anything else a website read as a page.
- `ContentSourceAssetsTests` in `AssetsReportTests.cs`: a copy made before the release has no recorded bytes or outcome;
  the report prints counts only.
- `ListingRouteTests` and `MarketplaceHostTests` ads carry the key in the title so two ads never read as one post; OLX's step
  pace spaces the reads, so a capture helper waits out idle turns.

## Frontend

The pnpm workspace publishes `packages/fe-scfd` as `@wod-sdk-beta/fe-scfd` with `./contracts`, `./kit` and
`./admin` exports. `apps/web` is the console: one route per page, composing `fe-scfd/admin`; `pnpm dev:demo` serves
it with synthetic data.

Rules: wod-ws/conventions/development/repo/structure/domain-structure.md
