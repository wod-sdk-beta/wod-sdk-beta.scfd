# 07 tests and CI

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `0401a774`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

`0401a774` is `1d54f2fd` plus one test commit that touches none of the files cited here. Measured by reading
files and counting only; nothing was built or run. Test counts are `[Fact]`/`[Theory]` attributes, with theory
rows not expanded. ECA repository tests are excluded (repository-layer review D).

## Summary

- Verdict: broad and mostly well built. 21 test projects with 2,211 test methods, plus 145 facts in the test kits. Eight broker conformance suites run
  against Module, Client and fake, every test asserts something, and the database waits are bounded.
- Top risk 1 (07-1): `Eca.Registration.Tests.Unit` (17 tests of the ECA startup sync planners) runs in no CI job and no
  package gate. Only the nightly compat run, which is no gate, runs it.
- Top risk 2 (07-2): the image conformance run executes 10 of its 57 selected cases. All 24 read, pull-feed,
  selector-delivery and preview cases are skipped, and the job still reports green.
- Top risk 3 (07-8, 07-7): there are 32 fixture databases set up by applying all 91 migrations, even though a migrated
  template exists. The nightly compat job runs all 21 test projects in a single 30-minute job with no hang timeout.
- Timing: one smaller instance of the timer-replay pattern remains (07-3). Two unit tests depend on the wall clock or
  on scheduling (07-4, 07-5). `codebase.md`'s test section has drifted in 6 places (07-23 to 07-27).

## Confirmed defects

### 07-1 (high) CI and the package gate never run `Eca.Registration.Tests.Unit`
- Status: open at HEAD `0401a774`; the lead doc merges it with 04-2 and 09-1.
- Layer: `.github/workflows/publish-docker-image.yml` · `B/tools/run-backend-tests.py`
- Where:
  - [`publish-docker-image.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-docker-image.yml#L48): the Unit job names 14 directories.
  - The other four backend jobs name 6 more (`:53`, `:58`, `:63`, `:68`). That makes 20.
  - `B/Scfd.BackendServices.slnx` holds 21 test projects. `Eca.Registration.Tests.Unit` ([L141](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Scfd.BackendServices.slnx#L141)) was added by
    0a54f501 on 2026-12-14 with no CI change.
  - [`run-backend-tests.py`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/run-backend-tests.py#L92-L96) runs exactly the named directories and discovers nothing.
  - [`publish-packages.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-packages.yml#L121-L126) (the package gate) omits the project as well.
- What: the project's 17 tests run nowhere that gates. `--solution` in the Unit job compiles the project but never
  tests it. Only [`core-latest.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/core-latest.yml#L55) runs it, and a red compat run is by design not a gate. No doc lists the project
  either: `codebase.md`, `file-references.md` and [`eca.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/eca.md#L18) all omit it.
- Reproduction: change `ContentPublisherSyncService` in a way that breaks one of its plan facts in
  `B/to-extract/eca/tests/Eca.Registration.Tests.Unit/`, then push. All five backend jobs pass, and
  `run-backend-tests.py` prints no line for the project. The convention requires the opposite ("must compare the
  projects selected per changed path before and after a split", `testing.md` § CI execution).
- Fix:
  - `run-backend-tests.py` takes tiers rather than directories (`--tier unit` covers `*.Tests.Unit` and
    `*.Tests.Architecture`; the others are `integration`, `migrations`, `conformance`, `adapters` and `e2e`). It reads
    the test projects from the slnx.
  - A `--check` mode fails when a test project in the slnx belongs to no tier or to two tiers. The Unit job runs that
    mode.
  - The workflow passes tiers. `publish-packages.yml` and `core-latest.yml` use the same runner (07-7, 07-15).

### 07-2 (medium) The image conformance run skips every read, feed, selector and preview case and reports green
- Status: open at HEAD `0401a774`.
- Layer: `.github/workflows/conformance.yml` · `B/tests/Scfd.Tests.Conformance` fixtures
- Where:
  - [`conformance.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L90-L102).
  - The image-mode declarers: [`PostClientFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Posts/PostClientFixture.cs#L25-L27) and
    [`Registration/ServiceFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Registration/ServiceFixture.cs#L37-L39).
  - The suites declare a source first: [`PostDeliveryBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Delivery/PostDeliveryBrokerConformance.cs#L221-L227) and
    [`SelectorDeliveryConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Delivery/SelectorDeliveryConformance.cs#L419), [`SubscriptionPreviewConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Delivery/SubscriptionPreviewConformance.cs#L130), [`Reads/ScfdReadBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Reads/ScfdReadBrokerConformance.cs#L67).
  - The skip: `B/tests/Scfd.Tests.Conformance/Skipping/ImageRunSkipSink.cs`.
- What: when `CONFORMANCE_BASE_URL` is set, `Declarer` throws `ImageRunSkipException`, and the sink reports the case
  as skipped.
  - Every case reaches `Declarer` before its first assertion in `PostDeliveryBrokerConformance` (10 of 10),
    `SelectorDeliveryConformance` (11 of 11), `SubscriptionPreviewConformance` (2 of 2) and
    `ScfdReadBrokerConformance` (1 of 1).
  - So do 23 of the 33 `RegistrationBrokerConformance` cases. Only the tenant and API key cases run: 10 of 57.
  - `TreatNoTestsAsError` counts discovered cases, not executed ones, so the job stays green.
  - The step comment ([`conformance.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L90-L92)) says that registration, reads, the pull feed, selector delivery and
    the subscription preview run against the image.
- Reproduction: run the step's own command with `CONFORMANCE_BASE_URL`/`CONFORMANCE_API_KEY` against any image. By the
  code path above, the TRX shows 10 passed and 47 skipped. Breaking `/api/subscriptions/{id}/events` in the image cannot turn the job red.
- Fix: the workflow already starts the image's PostgreSQL ([`conformance.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L67-L69)).
  - Export its connection string as `CONFORMANCE_DB_CONNECTION`.
  - Give the running-host fixtures a database-level declarer (`ModuleSourceDeclarer` over a module container pointed
    at that database) plus the seed writers, so every Client suite runs against the image, including Run, Subjects
    and SourceOverview, which the filter leaves out today.
  - Delete `SkippingTestFramework`, `ImageRunSkipSink` and `ImageRunSkipException`.

## Plausible

### 07-3 (low) The last instance of the timer-replay pattern: `PostSearchEndpointTests` advances a started host by days
- Layer: `B/packages/Hosting` (the broadcaster) · `B/tests/Scfd.Tests.E2E`
- Where:
  - [`PostSearchEndpointTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L510-L528): the host starts at [L512](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L512) (`CreateClient`) on the fake
    clock's 2000 start, then `Clock.Advance(TimeSpan.FromDays(1))` runs twice ([L521](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L521), [L528](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L528)).
  - Every `Scfd.Api` host runs `RunChangeBroadcaster`, whose `PeriodicTimer` uses a 500 ms `Window`
    ([`RunChangeBroadcaster.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Realtime/RunChangeBroadcaster.cs#L17), [L60](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Realtime/RunChangeBroadcaster.cs#L60)). It is added unconditionally at
    [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.cs#L44).
- What: each one-day advance replays 172,800 timer callbacks, 345,600 for the test. This is the same mechanism as the
  1.7-billion-tick contract-page hang fixed in 6e3bc9d6, at about 1/5,000 of the scale: slow, not a hang.
  - Every other E2E advance is 1 s or 1 min ([`RunFeedHubTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/RunFeedHubTests.cs#L71), [`PostSearchEndpointTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L718)).
  - Integration hosts register no `Hosting` timers (07-FP5).
- Run: `dotnet test tests/Scfd.Tests.E2E --filter FullyQualifiedName~Search_ShouldFilterAndSortByOneDateRange --logger trx`,
  first as is, then with the advances cut to one minute. Compare the durations.
- Fix:
  - The broadcaster arms a one-shot window timer only when a change is pending. That removes the idle 2 Hz wakeup in
    production and makes any advance safe.
  - The test passes `startAt:` with the scenario's start, so the clock agrees with the seeded 2026 dates.

### 07-4 (low) Pacing unit tests race the wall clock
- Layer: `B/tests/Scfd.Collection.Tests.Unit`
- Where:
  - [`FetchTestHost.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Collection.Tests.Unit/Fetching/FetchTestHost.cs#L68-L71): `TestClock` overrides only `GetUtcNow`.
  - [`PacedFetchTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Collection.Tests.Unit/Fetching/PacedFetchTests.cs#L243-L258) and the unbounded waits at [L113-L114](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Collection.Tests.Unit/Fetching/PacedFetchTests.cs#L113-L114) and [L250-L251](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Collection.Tests.Unit/Fetching/PacedFetchTests.cs#L250-L251).
- What: `Task.Delay(wait, clock)` in `SourceFetchHandler` ([`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L214))
  therefore sleeps for real.
  - `Paced_ShouldNotSend_WhenASiblingsRefusalPausedTheHostWhileItWaitedForItsReservedStart` must set the pause within
    the real 400 ms after its 5 ms poll sees the lease released.
  - If the thread pool stalls 400 ms or more, the request goes out and the "pause is checked again" assertion fails.
  - The `while (Disposals < 1)` loops have no deadline and depend on the blame timeout.
- Run: `Scfd.Collection.Tests.Unit` 200 times under a CPU stress load. Count failures of that theory.
- Fix: `FakeTimeProvider` in `FetchTestHost`. The test sets the pause, then advances to the reserved start. Bounded waits.

### 07-5 (low) `TwoCaptchaSolverTests` waits by counting 1,000 `Task.Yield` hops
- Layer: `B/tests/ScfdAdapters.Tests.Unit`
- Where: [`TwoCaptchaSolverTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Integrations/TwoCaptchaSolverTests.cs#L147-L150), used 5 times.
- What: after each fake-clock advance the solver resumes on the thread pool. 1,000 yields last a few milliseconds and
  are no time bound, so a loaded runner can exhaust them before the HTTP stub records the call.
- Run: `ScfdAdapters.Tests.Unit` 200 times under CPU load. Look for `UntilAsync` failures.
- Fix: a time-bounded wait (for example 5 s with 10 ms steps) from the shared helper in 07-10.

### 07-6 (low) `ScfdEngineTests` gives the cluster-wide snapshot horizon 2 s while parallel classes hold write transactions
- Layer: `B/tests/Scfd.Tests.Integration`
- Where:
  - [`ScfdEngineTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Engine/ScfdEngineTests.cs#L809-L821): 100 × 20 ms.
  - The open transactions: [`RunChangeFeedTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Engine/RunChangeFeedTests.cs#L35-L44) keeps an insert open for 750 ms, and `StoreBootTests` applies
    91 migrations to fresh databases. Neither is in the serialized "Post delivery transactions" collection.
- What: the feed shows an event only once no older transaction on the server is open ([`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L96-L97)). 2 s is the
  shortest of the 10 horizon waits, which range from 2 s to 30 s.
- Run: the Integration tier 20 times on a 2-core runner. Count "Committed fixture events did not pass the snapshot
  horizon".
- Fix: the shared wait from 07-10.

### 07-7 (medium) `core-latest` runs every tier in one 30-minute job with no hang timeout
- Status: unchanged at HEAD `0401a774`; the run still settles it.
- Layer: `.github/workflows/core-latest.yml`
- Where:
  - [`core-latest.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/core-latest.yml#L23) (`timeout-minutes: 30`) and [L55](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/core-latest.yml#L55)
    (`dotnet test Scfd.BackendServices.slnx -p:BackendSdkVersion=…`).
  - The fe job is at `:106-108`.
- What: all 21 test projects run, six of them on Testcontainers, while delivery needs five 30-minute jobs for the same
  set (shared `ci_plan.py` default, pipelines v0.18.0).
  - There is no `--blame-hang-timeout`, no incomplete-run check and no per-suite summary. A hang or a long night ends
    as a bare timeout, which reads like "core broke us".
  - The fe job runs lint, test and build but not `typecheck`. `fe-scfd`'s build checks only `tsconfig.build.json`, so
    test-file type breaks against the newest fe sdk go unseen.
- Run: dispatch `core-latest`, then compare its duration with the sum of the five backend jobs of the latest delivery
  run.
- Fix:
  - `run-backend-tests.py` accepts `--property Name=Value` for restore, build and test.
  - `core-latest` runs the delivery tier matrix through it with `BackendSdkVersion=$NEWEST`.
  - The fe job adds `pnpm typecheck` and the pnpm cache.

## Design improvements

### 07-8 (medium) 32 fixture databases apply all 91 migrations although the migrated template exists
- Layer: `B/tests/Scfd.Tests.Conformance` · `B/tests/Scfd.Tests.E2E`
- Where:
  - Conformance: 18 class-fixture instances, each on `PostgresServer.NewDatabase` plus a full migration, for example
    [`ModuleFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Registration/ModuleFixture.cs#L20-L25) and [`ServiceFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Registration/ServiceFixture.cs#L55).
  - E2E: 14 hosts. [`PostSearchEndpointTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L46) · [L165](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L165) · [L216](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L216) · [L510](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L510) · [L634](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L634) · [L673](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L673) · [L734](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L734), both contract page tests,
    [`IdentityConsoleTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/IdentityConsoleTests.cs#L40), [`ServiceAccessTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/ServiceAccessTests.cs#L29), [`EndpointAuthorizationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/EndpointAuthorizationTests.cs#L119),
    [`RequestSizeLimitTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/RequestSizeLimitTests.cs#L20) and [`ScfdApiFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/ScfdApiFixture.cs#L87).
  - Both tiers already reference [`ScfdTestDatabase.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Shared/ScfdTestDatabase.cs#L16) (`CreateMigratedAsync`). The Integration,
    adapter and source tiers use it.
- Fix: clone the template for every fixture or host that does not test creation (`test-databases.md` § Database
  templates: "point the host at the clone and keep its normal startup checks"). Keep fresh databases only for
  `StoreRefusalTests`, the store boot tests and the one shared `ScfdApiFixture` boot.

### 07-9 (medium) Two E2E tiers for one host, and the second one hand-builds its hosts
- Layer: `B/tests/Scfd.Tests.E2E` · `B/tests/ScfdSources.Tests.E2E`
- What: both tiers boot the one deployed host, `service/Scfd.Api`.
  - `ScfdSources.Tests.E2E` builds 21 private `WebApplication` hosts in 20 files through `builder.Configure()` on
    the real clock, for example [`SubjectsVerbTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdSources.Tests.E2E/SubjectsVerbTests.cs#L336-L356). The convention wants the
    SDK's `WebApiTestHost<T>`.
  - `EverySource.cs` is copied byte for byte in both tiers (`B/tests/Scfd.Tests.E2E/EverySource.cs`,
    `B/tests/ScfdSources.Tests.E2E/EverySource.cs`). Two more variants live in the adapter tiers.
  - Both tiers have a `DeploymentVerbsTests` that tests the same `config check` verb.
  - `ScfdSources.Tests.E2E` and `ScfdAdapters.Tests.*` follow neither `{Product}.Tests.{Tier}` nor the family form
    `Scfd.Sources.Tests.{Tier}` (domain-structure § Families).
- Fix:
  - One `Scfd.Tests.E2E` tier with one host fixture over `WebApiTestHost<Program>` (fake clock, `startAt`). Verb tests
    run through the host's own verb entry.
  - One `EverySource` per tier, kept in `tests/Shared`.
  - Rename the source tiers `Scfd.Sources.Tests.{Unit,Integration}`.

### 07-10 (low) Ten hand-rolled horizon waits with budgets from 2 s to 30 s
- Layer: `B/tests/Shared` · `B/packages/Testing`
- Where:
  - [`ScfdEngineTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Engine/ScfdEngineTests.cs#L811) (2 s), [`Posts/PostHost.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Posts/PostHost.cs#L79) (5 s), [`Subjects/SubjectReadTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Subjects/SubjectReadTests.cs#L190) (10 s),
    [`Tagging/SectionImpliedTagsTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Tagging/SectionImpliedTagsTests.cs#L446) (5 s).
  - [`ScfdSources.Tests.E2E/ListingRouteTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdSources.Tests.E2E/ListingRouteTests.cs#L310), [`OcharoRegistryHostTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdSources.Tests.E2E/OcharoRegistryHostTests.cs#L120) and
    [`MarketplaceHostTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdSources.Tests.E2E/MarketplaceHostTests.cs#L337) (5 s each).
  - [`Scfd.Tests.Migrations/MigratedRowReadTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Migrations/MigratedRowReadTests.cs#L377) (30 s), [`SelectorDeliveryConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Delivery/SelectorDeliveryConformance.cs#L475)
    (5 s) and [`SubjectsBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Subjects/SubjectsBrokerConformance.cs#L317) (30 s).
- What: most of these return the short page on timeout, so the failure surfaces later as a count mismatch.
- Fix: one bounded `UntilAsync(read, ready, budget)` with one budget, in `tests/Shared` and in the test kit, that fails
  with the last page it read. It also replaces 07-5's yield loop and 07-4's unbounded loops.

### 07-11 (low) Duplicated test helpers and builders
- Layer: test projects
- What:
  - `DataAsync` (envelope unwrap) is copied in 17 files, `PostAsync` in 10, `Unique` in 9 and `Envelope` in 11.
    `new Capture` literals appear in 27 files.
  - `SelectorContractNormalizer` ([`SelectorContractPagesTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/Contract/SelectorContractPagesTests.cs#L276)) copies
    `ContractNormalizer` ([`Contract/ContractNormalizer.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/Contract/ContractNormalizer.cs#L12)) and adds only the selector-version item id.
  - Three conformance seed writers carry raw SQL column lists: [`Sources/ProcessedAnswerSeedWriter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Sources/ProcessedAnswerSeedWriter.cs#L21) · [L51](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Sources/ProcessedAnswerSeedWriter.cs#L51),
    [`Runs/RunSeedWriter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Runs/RunSeedWriter.cs#L24) and [`Posts/CatalogEntrySeedWriter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Posts/CatalogEntrySeedWriter.cs#L19). `SubjectSeedWriter` writes through the
    product's writers.
- Fix:
  - One API-envelope helper per HTTP tier and one `Captures` builder in `tests/Shared`.
  - `ContractNormalizer` takes an optional selector version.
  - The seed writers go through the product's writers.

### 07-12 (low) The conformance `ServiceFixture` leaves the worker on
- Layer: `B/tests/Scfd.Tests.Conformance`
- Where: [`ServiceFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Registration/ServiceFixture.cs#L58-L63). Compare [`PostClientFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Posts/PostClientFixture.cs#L48),
  [`RunClientFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Runs/RunClientFixture.cs#L36) and `ScfdApiFixture`.
- What: the worker stays idle only because its fake clock never advances. Its one poll at
  [`ScfdWorker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/ScfdWorker.cs#L87) never completes.
- Fix: set `Scfd:Worker:Enabled=false` as the sibling fixtures do.

### 07-13 (low) 385 of 2,356 test methods (test projects and kits) do not follow `{Unit}_Should{Expectation}_When{Condition}`
- Layer: test projects
- Where:
  - `ScfdSources.Tests.E2E` 141 of 159, for example [`ProcessingRoutesTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdSources.Tests.E2E/ProcessingRoutesTests.cs#L36).
  - `ScfdAdapters.Tests.Unit` 175 of 457, for example [`DeclaredContentSourceGateTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/DeclaredContentSourceGateTests.cs#L22).
  - `Scfd.Tests.Unit` 18, `ScfdAdapters.Tests.Integration` 18, `Scfd.Tests.E2E` 13 (for example
    `DeploymentVerbsTests.cs:15`), `Be.Abstractions.Pending.Tests.Unit` 11, `Scfd.Tests.Integration` 8.
- Fix: rename per `testing.md` § Method naming when each file is next touched. HTTP tests name the status.

### 07-14 (low) Wasted or loosely scoped workflow work
- Layer: `.github/workflows`
- What:
  - [`conformance.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L13-L14) re-tests the unchanged `latest` image every night. The post-publish trigger already covers
    each release.
  - [`conformance.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L9-L11) and [L34-L37](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L34-L37) also fire after a docs-only `main` run that published nothing.
  - `WOD_PACKAGES_TOKEN` is set as job-level env ([`conformance.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L43), [`core-latest.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/core-latest.yml#L26), [L76](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/core-latest.yml#L76)), so every step and
    third-party action sees it.
  - The Unit job runs the Python tool tests first in the same `bash -e` chain ([`publish-docker-image.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-docker-image.yml#L47-L48)), so a
    Python failure hides every .NET unit result.
- Fix: drop the conformance schedule and keep dispatch. Set the token on the restore and test steps only. Give the
  Python tests their own check.

### 07-15 (low; publishing is paused) The package gate keeps its own suite list
- Layer: `.github/workflows/publish-packages.yml`
- Where: [`publish-packages.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-packages.yml#L119-L126) and [L311](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-packages.yml#L311).
- What: two hand-written `for` loops run the suites. They have no hang timeout, stop at the first failure, and pick a
  different set from CI.
  - `unlist` (`:311`) is not behind `vars.PUBLISH_PACKAGES`, unlike `plan`.
- Fix: gate through `run-backend-tests.py --tier …` (07-1), and put `unlist` behind the same variable.

## Doc drift

All of these sit in `engineering/codebase/codebase.md` unless the item says otherwise. The layer is the doc.

- 07-23 (low) [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L29-L31) says ECA holds the packages `Abstractions`, `Aggregates` and `Validation`, with the
  tiers `Eca.Tests.Unit` and `Eca.Tests.Architecture`.
  - The tree has `Abstractions`, `Aggregates`, `Domain`, `Persistence`, `Registration`, `Testing` and
    `SocialMedia/*`. No `Validation` project exists.
  - It has five tiers. The doc misses `Eca.Abstractions.Tests.Unit`, `Eca.Registration.Tests.Unit` and
    `Eca.Testing.Tests.Unit`.
  - `:32-34` lists `to-extract/be/` without `Testing` and `Be.Testing.Enums.Tests.Unit`.
- 07-24 (low) [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L50-L57): the tier list misses 8 of 21 test projects. Those are `Scfd.Collection.Tests.Unit`,
  the three ECA tiers above, `Be.Testing.Enums.Tests.Unit`, `Ore.Testing.Tests.Unit`, `Platforms.Tests.Unit` and
  `Countries.Tests.Unit`.
  - It calls `E2E` "the generic host" and `ScfdSources.Tests.E2E` "the source host". Both boot the one host,
    `Scfd.Api` (07-9).
  - `Architecture` also holds `EnumNamingTests`.
  - `ScfdAdapters.Tests.Integration` covers more than "Ocharo and OLX pipelines": also Afisha, Telegram, Instagram,
    catalog import and setup, and rental terms.
- 07-25 (low) [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L7) says the slnx groups `Packages/`, `Sources/`, `Services/` and `Tests/`.
  - The slnx holds `Packages/{Collection,Delivery,Registries,Scfd}`, `Services/{Scfd,RealEstate}`, `ToExtract/…` and
    `Tools/`, with test projects in per-family `Tests/` subfolders ([`Scfd.BackendServices.slnx`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Scfd.BackendServices.slnx#L2-L146)).
  - It has no `Sources/` folder. `delivery/` is described nowhere.
- 07-26 (low) [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L155-L157) says image-run seeding cases skip "until the startup registry sync is designed".
  - That sync landed in 0a54f501 (`ScfdContentPackageSyncHook`). What blocks the cases is that the image run has no
    database-level declarer (07-2).
  - `:160` names only `SubjectClientFixture` as database-seeded. The Run and SourceOverview client fixtures seed the
    same way ([`conformance.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L90-L92) says so).
- 07-27 (low) Smaller drift in `codebase.md`:
  - `:98-99` says the conformance pull helpers wait up to five seconds. [`SubjectsBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Subjects/SubjectsBrokerConformance.cs#L317) waits 30 s.
  - `:182` names a class `AssetsReportTests`. [`AssetsReportTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdSources.Tests.E2E/AssetsReportTests.cs#L14) declares
    `partial class ContentSourceAssetsTests`.
  - `:72-73` says the Unit job "runs unit and architecture tests". It runs 14 of the 15 (07-1).
- 07-28 (low) [`publish-packages.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-packages.yml#L4-L7) and [`packable-projects.sh`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/scripts/packable-projects.sh#L5-L8) say the
  to-extract ECA, SocialMedia, OMD, ORE and `Validation` packages ship on the be line. Every to-extract csproj sets
  `<IsPackable>false</IsPackable>`, and no `Validation` project exists.
- 07-29 (low, outside this area) [`file-references.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.claude/rules/file-references.md#L66) says ORE's `UrlParts` is "used by ECA's category
  path parser". [`ore.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/ore/ore.md#L11) says nothing uses it, and a grep finds no consumer.

## Missing tests

- 07-16 (medium) The SCFD package family has no layer rule.
  - Layer: Architecture tier (`Scfd.Tests.Architecture`).
  - `B/tests/Scfd.Tests.Architecture/Naming/*` holds only naming rules.
  - [`Directory.Build.targets`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L18-L240) checks Sources, Delivery, ECA, OMD, Countries, Platforms, Posts, ORE and Be, but
    nothing for `packages/{Domain,Abstractions,Module,Client,Testing,Hosting}`.
  - So CLAUDE.md's "A package references only what its layer row allows" is enforced nowhere. Nothing would catch
    `Client` referencing `Module`, or `Abstractions` taking core or a framework reference.
  - Fix: one NetArchTest and assembly-reference rule set per domain-structure § Layers.
- 07-17 (medium) `RunChangeBroadcaster`'s restart and resync paths have no test.
  - Layer: Unit tier (`Scfd.Tests.Unit`), using a fake `IRunChangeFeed`, fake hub clients and a `FakeTimeProvider`
    with a fixed start.
  - Untested: a failed cycle restarts after 5 s and sends `RunsResync` to every console
    ([`RunChangeBroadcaster.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Realtime/RunChangeBroadcaster.cs#L29-L53)), and a feed resync is forwarded ([L106-L109](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Realtime/RunChangeBroadcaster.cs#L106-L109)).
  - `RunFeedHubTests` covers push, window and auth. `RunChangeFeedTests` covers the feed, not the broadcaster.
- 07-18 (low) The Client's `ApiPostProcessingBroker` has no test.
  - Layer: Conformance tier (a `PostProcessingBrokerConformance` in `packages/Testing`, run by Module and Client).
  - [`ApiPostProcessingBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Posts/ApiPostProcessingBroker.cs#L11-L15) is never resolved through the client, so its
    `limit`/`contentSourceId` query is untested.
  - It is the only Client broker without a conformance suite.
- 07-19 (low) The Search lane's pure helpers have no Unit test.
  - Layer: Unit tier.
  - `PostSearchDates.Validate`, `SortBy` and `Order` ([`PostSearchDates.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Search/PostSearchDates.cs#L9-L35)).
  - `PostSearchRequestHash.Create` ([`PostSearchRequestHash.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Search/PostSearchRequestHash.cs#L12-L25)): equal criteria must give equal keys, and
    tenant, page size, AI configuration and ranking version must each change the key.
  - Today they are reached only through E2E host boots.
- 07-20 (low) Several marketplace readers have no negative path.
  - Layer: Unit tier (`B/tests/ScfdAdapters.Tests.Unit/Sources/{Source}`).
  - `Hata` (3 tests), `Joymee` (2), `BirBir` (3), `Realt24` (7) and `Immo` (13) have no unexpected-page or
    changed-layout case. `Domtut`, `Olx`, `Realting`, `SalomUy` and `Telegram` do.
- 07-21 (low) The two build analyzers have no test.
  - Layer: Unit tier, with an analyzer test harness.
  - `B/tools/InterfaceDocumentation/InterfaceDocumentationAnalyzer.cs` and `DocumentationBudgetAnalyzer.cs` (178 lines)
    gate every contract package build.
- 07-22 (low) ORE's `UrlParts` has neither a test nor a consumer.
  - Layer: `B/to-extract/ore`.
  - `B/to-extract/ore/packages/Urls/UrlParts.cs`. `Ore.Testing.Tests.Unit` covers only `UrlChecks`.
  - Fix: delete it until a consumer exists (sdk-extraction § Remove; [`ore.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/ore/ore.md#L11) says "nothing yet").

## False positives

- 07-FP1: two tests use fixed sleeps, [`RunChangeFeedTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Engine/RunChangeFeedTests.cs#L44) (750 ms) and [`RunFeedHubTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/RunFeedHubTests.cs#L64) (500 ms). Both
  back negative assertions ("nothing before commit", "nothing before the window closes"). Waiting a fixed time is
  inherent to that kind of check.
- 07-FP2: [`run-backend-tests.py`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/run-backend-tests.py#L79) picks the slowest test by comparing TRX `duration` strings. TRX writes fixed-width
  `hh:mm:ss.fffffff`, so string order is time order.
- 07-FP3: `codeql.yml` passes no `WOD_PACKAGES_TOKEN`. That is fine, because pipelines v0.18.0 `codeql.yml` runs
  `build-mode: none` and restores nothing.
- 07-FP4: `conformance.yml` tests tag `latest` while checking out the triggering `head_sha`. The two match: only a
  release moves `latest`, delivery runs on one ref are queued (`queue: max`), and a docs-only run leaves the code
  unchanged.
- 07-FP5: Integration hosts advance their `FakeTimeProvider` by hours and days (`PostStoreTests`, `CaptureScrubTests`,
  `ModuleRegistrationStoreTests`). They build a bare `ServiceProvider` without Hosting, so they start no periodic timer
  and nothing replays. The worker and scrub loops use one-shot `Task.Delay` timers.
- 07-FP6: the conformance Client fixtures run on the fake clock's 2000 start. They never advance it and never call
  `SetUtcNow`, so nothing replays.
- 07-FP7: the TwoCaptcha and Instagram stubs await `Task.Delay(Timeout.Infinite, ct)`. They cannot hang: the solver's
  deadline runs on the fake clock that the test advances, and the Instagram client's 10 ms HTTP timeout cancels the
  token.
- 07-FP8: `ScfdApiCollection` shares one host and database across 17 classes. Is that a flake source? No: one xUnit
  collection runs its classes one at a time, and every test uses unique names.
- 07-FP9: [`run-backend-tests.py`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/run-backend-tests.py#L70) requires `passed > 0`. It never meets an all-skipped image run, because only
  `conformance.yml` runs image mode, without the runner.

## Checked, nothing found

- Tier ownership (counts are test attributes):
  - `Scfd.Tests.Unit` 529: engine rules, client wire, deployed-host composition, no I/O.
  - `Scfd.Tests.Architecture` 1, plus kit bases.
  - `Scfd.Tests.Integration` 350: the module over template clones.
  - `Scfd.Tests.Migrations` 75: fresh databases and the full rollback round trip, independent of the template.
  - `Scfd.Tests.Conformance` 3 of its own, plus 87 broker-suite facts × Module, Client and fake. `ScfdRead` has no
    fake.
  - `Scfd.Tests.E2E` 95 and `ScfdSources.Tests.E2E` 159.
  - `ScfdAdapters.Tests.Unit` 457 and `ScfdAdapters.Tests.Integration` 35.
  - `Scfd.Collection.Tests.Unit` 155 and `Scfd.Collection.Tests.Architecture` 6.
  - to-extract tiers: 346 in total.
- Little duplication between tiers: E2E registration tests check HTTP problem shapes and auth, while the conformance
  suite checks broker behavior.
- Assertions: every test asserts. Three tests that a heuristic flagged assert through a helper (`ShouldBeRefused`).
- Waits in the Integration, E2E and Migrations tiers are bounded. The only unbounded loops are 07-4's.
- Culture: no test formats or parses a culture-sensitive number or date without `InvariantCulture`.
- Shared state: the only static mutable counter, `RunSeedWriter.slots`, uses `Interlocked`.
- HTTP surface: every route in `packages/Hosting`, `Scfd.Api` and `Scfd.RealEstate.Api` has an E2E or conformance
  case.
  - `EndpointAuthorizationTests` checks all of them for 401.
  - Ownership hiding answers 404 for foreign subscriptions ([`EngineAccessTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/EngineAccessTests.cs#L241-L244)).
  - Every Client broker except 07-18 has a conformance runner.
- Sources: each of the 17 readers has a Unit folder, and the five pipeline families have Integration tests.
- Golden contract pages are rewritten only under `SCFD_WRITE_CONTRACT=1`, and verify mode is the default.
- `HostFilteringTests` reads `deploy.yml`, and the backend jobs' `paths` include that file.
- `run-backend-tests.py`:
  - It restores and builds once per job, then tests with `--no-build` in one configuration.
  - It applies a 5-minute hang timeout.
  - It fails on an aborted or incomplete TRX, and on any run that passed nothing.
  - It uses a fresh results folder per run and sanitizes failure names. `tools/tests` covers each of these branches.
- Workflows: actions are pinned by SHA, and `persist-credentials: false` is set except where a tag push needs the
  credentials. The NuGet and pnpm caches come from shared `ci.yml`. The `queue: max` concurrency without
  `cancel-in-progress` follows the descriptor rule.
- What runs on push and on pull request:
  - A push to any branch runs delivery: CI, then a release on `main` or a candidate on other branches.
  - A pull request runs CI only.
  - A `main` push that changes more than docs also runs CodeQL.
  - After a `main` publish, conformance runs.
  - Scheduled: CodeQL weekly, `core-latest` and conformance nightly.
  - By hand: `publish-packages`, which is also disarmed by a repository variable.
- `publish-packages.yml` pushes the tag before it publishes. It builds with read-only rights, publishes the exact
  verified archive from a separate job, and creates no GitHub Release.
