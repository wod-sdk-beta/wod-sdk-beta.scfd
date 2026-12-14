# 01 contract -- Abstractions, Domain, Client, Hosting, wire formats, contract.md

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01); Core links to [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

No finding repeats the repository-layer reviews
[A](repository-layer-a-aggregates.md), [B](repository-layer-b-write-safety.md),
[C](repository-layer-c-routes.md) and [D](repository-layer-d-tests-core.md).

## Summary

- Health: the contract compiles into a coherent three-form shape (Module, Client, fake) with good conformance coverage,
  and the post-source -> content-source rename is clean in code and goldens. The weak spots are the edges around it.
- Top risk 1: `engineering/architecture/contract.md` no longer describes the system: its access table, permission and
  state vocabulary, engine-seam namespaces and wire keys predate the 12-09 renames, the 12-10 Collection move and the
  removal of containers and permission (01-9 to 01-12). A consumer reading it builds against fields that do not exist.
- Top risk 2: the shared pool lets any tenant key with `pipelines:manage` or `pipelines:run` rewrite, disable or cancel
  pipelines every tenant depends on, while contract.md promises 403/404 (01-9, 01-16).
- Top risk 3: the Client has two diverging HTTP senders; the registration one lets a timeout escape as an exception,
  neither carries typed error metadata, and none of the clients get the SDK resilience the HTTP convention requires
  (01-1, 01-3, 01-17). A subscription's `schema` is free text, so a typo silently serves `wod.post.v1` (01-2).
- Abstractions is oversized: consumer contract, source-author seams, real-estate listing parsing and rules engines in
  one package (01-18); naming leftovers (container, family, handle, harvest, State) remain in docs and messages.

---

## Confirmed defects

### 01-1 (medium) The registration client throws on a timeout instead of returning `ExternalUnavailable`

- Status: open at HEAD `0401a774`.
- Layer: `B/packages/Client`.
- Where: [`ApiRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Registration/ApiRegistrationBroker.cs#L110-L117) catches only `HttpRequestException` and
  `JsonException`. An elapsed `HttpClient.Timeout` raises `TaskCanceledException` (an `OperationCanceledException`), so it
  escapes the `Result` contract. The other brokers' sender handles it:
  [`ScfdDataHttp.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ScfdDataHttp.cs#L54) (`catch (OperationCanceledException) when (!ct.IsCancellationRequested)`).
- Reproduction: `services.AddScfdClient(o => { o.BaseAddress = …; o.ApiKey = … }).ConfigureHttpClient(c => c.Timeout =
  TimeSpan.FromMilliseconds(50)).ConfigurePrimaryHttpMessageHandler(() => new DelayHandler(TimeSpan.FromSeconds(1)))`, then
  `await broker.GetTenantAsync(id)`. It throws `TaskCanceledException`. The same setup on `AddScfdRunClient()` with
  `IRunBroker.GetAsync` returns `Fail(ExternalUnavailable, "The SCFD service timed out.")`.
- Fix: delete `ApiRegistrationBroker.SendAsync`/`ReadProblemAsync` and route every broker through one sender
  (see 01-17). The sender keeps the caller-cancel rethrow and maps a client timeout to `ExternalUnavailable`.

### 01-2 (medium) A subscription's `schema` is unvalidated, so a typo silently delivers `wod.post.v1`

- Status: open at HEAD `0401a774`.
- Layer: `B/packages/Module` (Delivery), with the vocabulary in `B/packages/Abstractions`.
- Where: [`ModuleDeliveryBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L338) checks only `Schema.Length > 200`.
  `RenderPayload` ([L368-L371](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L368-L371)) maps only when `schema == PostEnvelopeConstants.EventSchema`. The selector matcher's event-only
  gate ([`SubscriptionSelectorMatcher.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/SubscriptionSelectorMatcher.cs#L30)) compares the same string.
  `SubscriptionDeclaration.Schema` ([`SubscriptionDeclaration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/SubscriptionDeclaration.cs#L19)) is a free `string?`.
- Reproduction: `SubscribeAsync(new SubscriptionDeclaration { TenantId = t, Selector = s, Name = "x", Schema = "wod.event.V1" })`
  returns Ok, and the subscription reads back `schema: "wod.event.V1"`. `PullAsync` then serves the raw `wod.post.v1`
  payload (`base`, `links`). The selector's `no-schema` gate never fires, so a listing or news post that matches the tags
  is delivered to an event consumer. Preview has the same gap ([`ModuleSubscriptionPreviewBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleSubscriptionPreviewBroker.cs#L40)).
- Fix: make the schema a closed vocabulary in Abstractions, such as a `DeliverySchemaType` enum (`Post`, `Event`)
  serialized as the schema ids, or a validated set on `PostEnvelopeConstants`. Refuse anything else with `Validation` in
  every form (Module, fake, preview).

### 01-3 (low) The HTTP form drops typed error metadata, so `RunErrors` is not "returned alike" by every form

- Status: open at HEAD `0401a774`.
- Layer: `B/packages/Client`.
- Where: [`ContentSourceRunQuery.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Runs/ContentSourceRunQuery.cs#L87-L100). `RunErrors` is documented as "the errors of
  the run reads every form returns alike". `PageTokenInvalid()` carries `Metadata["messageKey"] = "PageTokenInvalid"`, and
  the host writes it into the problem (asserted in [`ContentSourceRunPagesEndpointTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/ContentSourceRunPagesEndpointTests.cs#L72)).
  [`ScfdDataHttp.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ScfdDataHttp.cs#L37-L51) reads only `detail`/`title` and builds `AppErrorFactory.Validation(message)` with no metadata.
- Reproduction: `ApiRunBroker.ListByContentSourceAsync(id, new() { PageToken = "not a token!" })` returns `Validation`
  with `Metadata == null`. `ModuleRunBroker` and `FakeRunBroker` return `Metadata["messageKey"] == "PageTokenInvalid"`.
  A consumer that translates by `RunErrors.PageTokenInvalidKey` gets different behavior per form.
  [`RunBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Runs/RunBrokerConformance.cs#L205-L206) asserts only `.Type`.
- Fix: `ProblemBody` reads the problem's extension members, and the sender copies `messageKey` (and any extension) into
  `AppError.Metadata`. Conformance asserts `messageKey` (01-M3).

### 01-4 (low) The `IsAiAllowed` alias makes the last writer win, which contract.md denies

- Status: open at HEAD `0401a774`.
- Layer: `B/packages/Abstractions` (Sources).
- Where: [`ContentSourceRegistration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceRegistration.cs#L19-L30) and [`Sources/ContentSourceModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceModel.cs#L33-L41).
  The init setter rewrites `ModelProcessingModeType` whenever the alias disagrees with it. [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L52-L54) says
  "`modelProcessing` wins whatever the property order".
- Reproduction: `new ContentSourceRegistration { Spec = s, ModelProcessingModeType = ModelProcessingModeType.Manual,
  IsAiAllowed = false }` yields `Off`, not `Manual`. JSON `{"modelProcessingModeType":"auto","isAiAllowed":false}` also
  yields `Off`, because System.Text.Json sets init properties in document order.
- Fix: delete the `IsAiAllowed` alias from both records and from the wire (Prototype: no aliases). Callers read
  `ModelProcessingModeType != Off`, which `ExtractionRequest.IsAiAllowed` already does as a derived input. Update
  [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L52-L54) and the conformance cases that set it ([`RegistrationBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Registration/RegistrationBrokerConformance.cs#L246) · [L658](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Registration/RegistrationBrokerConformance.cs#L658)).

---

## Plausible

### 01-P1 (low) `[FromQuery] CancellationToken` puts `ct` into the OpenAPI document

- Layer: `B/packages/Hosting`.
- Where: [`RunsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L137), [`Posts/Controllers/PostsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Posts/Controllers/PostsController.cs#L38) · [L89](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Posts/Controllers/PostsController.cs#L89),
  [`Sources/Controllers/AvailableContentSourcesController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Sources/Controllers/AvailableContentSourcesController.cs#L22). Binding still works (`CancellationTokenModelBinder` wins).
  However, ApiExplorer gives these parameters the Query source, and the SDK maps OpenAPI on local runs
  ([`ApiDefaultsExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Meta/ApiDefaultsExtensions.cs#L213-L217)).
- Run: start `Scfd.Api` locally and read `/openapi/v1.json`. Look for a `ct` parameter, or its expanded properties, on
  `GET /api/hosts`, `GET /api/posts/{postId}`, `DELETE /api/post-merges/{mergeId}` and `GET /api/content-sources/available`.
- Fix: drop the `[FromQuery]` attribute, as every other action does.

### 01-P2 (low) Each request resolves its caller three times, with a database key read each time

- Layer: `B/packages/Hosting` (Access).
- Where: `HostConfiguration.cs:90` puts `AnyCaller` on every controller. Each action adds its own policy, so two
  `ScfdAccessRequirement`s run [`ScfdAccessAuthorizationHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Access/ScfdAccessAuthorizationHandler.cs#L13), and the action calls `callers.ResolveAsync` again
  (for example [`RunsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L30)). For an API key, each call is `IRegistrationBroker.GetApiKeyAsync`
  ([`CallerResolver.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Access/CallerResolver.cs#L47)), on top of the authentication handler's `FindLiveByHashAsync` and `TouchAsync`.
- Run: enable EF and Npgsql command logging, make one `GET /api/runs/{id}` with a tenant key, and count the
  `api_keys` reads. Code reading predicts 3 plus authentication's 1 and the touch.
- Fix: resolve once per request and keep the result in `HttpContext.Items`. Or put the tenant id and scopes on the
  authenticated principal at authentication time, so `CallerResolver` reads only claims.

---

## Design improvements

### 01-16 (medium) Pipeline writes and run controls let one tenant change shared pool work

- Layer: `B/packages/Abstractions` (`ScfdScopeConstants.TenantScopes`) and `B/packages/Module/ApiOperations`
  (Registration, Runs handlers).
- Where: containers are gone (v0.4 Iteration 6), so every pipeline is in the shared pool. Yet `PipelinesManage` and
  `PipelinesRun` remain tenant scopes ([`ScfdScopeConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/ScfdScopeConstants.cs#L40-L43)), and the handlers
  check only that the pipeline exists:
  - [`RunsRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Runs/Handlers/RunsRequestHandler.cs#L117-L118) (`IsAllowedAsync`) covers start, cancel and read.
  - [`PipelinesRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Registration/Handlers/PipelinesRequestHandler.cs#L32-L48) (update) refuses only limits, pacing and port.
  - `SavePipelineStageCommand` (`:87-98`) is the stage save.
  - `SetPipelinePausedCommand` ([`RunsRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Runs/Handlers/RunsRequestHandler.cs#L91)) is the pause.
- Effect: a tenant key with `pipelines:manage` can PUT `schedules: []` on a pipeline another tenant's subscription
  follows, which disables every work kind. The PUT returns 200, and the E2E test endorses it
  ([`TenantContentSourceAccessTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/TenantContentSourceAccessTests.cs#L79-L81)). A key with `pipelines:run` can cancel that
  tenant's runs. No production setup issues these scopes today (grep of `sources/` and `service/`). Today's exposure is
  therefore a hand-issued key.
- Fix (the final shape): pipeline create, update, stage save, pause, start and cancel become operator-only. Drop
  `PipelinesManage` and `PipelinesRun` from `TenantScopes`, and apply `AccessPolicies.Operator` on those routes. This
  matches the open v0.4 item "Remove pipeline create, update and stage saves; operators only enable or disable"
  ([`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L258-L259)). Rewrite contract.md § Access to match (01-9).

### 01-17 (medium) The Client has duplicated senders, no resilience, and order-dependent registration

- Layer: `B/packages/Client`.
- Two senders diverge:
  - `ApiRegistrationBroker.SendAsync` (`:80-118`) handles neither timeouts (01-1) nor a body read without
    `Content-Length`.
  - `ScfdDataHttp.SendAsync` ([`ScfdDataHttp.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ScfdDataHttp.cs#L14-L56)) is shared by every other broker but
    lives in `Delivery/`.
  - `DataEnvelope` and `ProblemBody` live in `Registration/`.
  - The `unwrapped` parameter ([`ScfdDataHttp.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ScfdDataHttp.cs#L14) · [L24-L29](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ScfdDataHttp.cs#L24-L29)) has no caller.
- No resilience: every `AddHttpClient<…>` call is plain ([`ScfdClientServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/ScfdClientServiceCollectionExtensions.cs#L30) · [L45](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/ScfdClientServiceCollectionExtensions.cs#L45),
  [`Delivery/ScfdDataClientServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ScfdDataClientServiceCollectionExtensions.cs#L16-L19), `Runs/…:16`, `Sources/…:16`, `Subjects/…:17`). The
  HTTP convention requires `AddResilientClient`/`AddSdkResilience`
  (`wod-ws/conventions/development/backend/dotnet/core/mla/domains/integrations/http/http.md` § Registration).
- No builder access: four of the six registrations return `IServiceCollection`, so a consumer cannot attach a handler
  (the conformance fixtures work around this with `ConfigureAll<HttpClientFactoryOptions>`,
  [`RunClientFixture.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Conformance/Runs/RunClientFixture.cs#L45)).
- Order-dependent credentials: `ScfdHttp.WithCredentials()` ([`ScfdHttp.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/ScfdHttp.cs#L35-L42)) reads the `ScfdClientRegistration`
  present at call time. `AddScfdRunClient()` called before `AddScfdClient` silently sends no Identity token, and every
  call answers 401.
- Fix: keep one internal `ScfdHttp.SendAsync` in the package root, with one envelope and one problem reader that
  carries metadata (01-3). Register every broker through one `AddScfdClient(configure, brokers)` or a returned builder
  that applies `AddSdkResilience` (retrying safe methods only). Fail fast when a broker registration finds no
  `AddScfdClient`.

### 01-18 (medium) Abstractions mixes four packages' worth of surface

- Layer: `B/packages/Abstractions` (254 files, 8.6k lines).
- What shares one package today:
  - Consumer contract (brokers, models, routes, wire): what Haven, Events and the fe mirror use.
  - Source-author and engine seams: `Steps/*` (`ISourceAdapter`, `IStepBroker`, `IStepContext`, `ICaptureProcessor`,
    `ICaptureProcessTrace`, `IContentSourceRequestLease`, `IContentSourceRunLimitsResolver`) and `Sources/IContentSourceCatalog*`,
    `IContentSourceSectionCatalog`, `IContentSourcePipelineValidator`. Only `sources/*` and Module implement or call them.
  - The real-estate listing vocabulary and parser: `Extraction/ListingFieldInput.cs` (534 lines of JSON, regex and
    currency parsing), `ListingEnums.cs` (14 enums), `ListingProjection.cs`, `IListingFieldMap`, `Search/RealEstate*`,
    `Reads/IRealEstateSearchBroker.cs`, and Domain's `RealEstateListingType`/`ListingUseType`.
  - Rule engines: `ContentSourcePostQuerySelection.cs` (393 lines), `SelectorRules.cs`, `ContentSourceSummaryRules.cs`,
    `SubjectQueryRules.cs`.
- Problems: lego grain (a second consumer takes each part alone); sdk-extraction "decide by belonging" (housing
  listings are not content collection); contract-first, since `IListingFieldMap.Project(ListingFieldInput)`
  ([`Extraction/IListingFieldMap.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Extraction/IListingFieldMap.cs#L23)) takes a library class as a parameter. [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L6) says "Interfaces and
  models only".
- Fix: consumer contract stays in `Scfd.Abstractions`. Step and adapter seams move to the Collection family, beside
  `ICaptureReader`, or to their own `Scfd.Steps.Abstractions`. Listings move to `to-extract/listings/` as they are
  (sdk-extraction § Decision). The rule engines become the rules package the backlog already names
  ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L398)).
- The one-file `delivery/Abstractions` package (`PostQueryConstants` only) shares the root namespace
  `WoD.Sdk.Beta.Be.Scfd.Delivery` with Abstractions' `Delivery/` folder. Give the Delivery family its own namespace
  root, or fold the constants back until the family has a second piece.

### 01-19 (medium) Routes and request bodies are duplicated as literals on both sides of the HTTP mirror

- Layer: `B/packages/Abstractions` (route constants), `B/packages/Hosting`, `B/packages/Client`.
- Where, literals used where no constant exists or an existing constant is ignored:
  - Runs: `"api/runs"`, `"/api/pipelines/{id}/pause"` and `"/api/hosts"` ([`RunsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L22) · [L122](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L122) · [L135](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L135);
    [`ApiRunBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Runs/ApiRunBroker.cs#L14) · [L61](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Runs/ApiRunBroker.cs#L61) · [L65](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Runs/ApiRunBroker.cs#L65)).
  - Subscriptions: `"api/subscriptions"` and `"api/subscriptions/preview"` ([`SubscriptionsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Delivery/Controllers/SubscriptionsController.cs#L18),
    [`SubscriptionPreviewController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Delivery/Controllers/SubscriptionPreviewController.cs#L17)), though `DeliveryRouteConstants` exists.
  - Posts: `"captures"`, `"observations"` and `"/api/post-merges"` ([`PostsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Posts/Controllers/PostsController.cs#L49) · [L61](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Posts/Controllers/PostsController.cs#L61) · [L73](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Posts/Controllers/PostsController.cs#L73) · [L87](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Posts/Controllers/PostsController.cs#L87), though
    `PostRouteConstants.Merges` exists; [`ApiPostBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Posts/ApiPostBroker.cs#L15) · [L19](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Posts/ApiPostBroker.cs#L19)).
  - Processing: `"api/posts/{postId}/processing"` ([`PostProcessingController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Posts/Controllers/PostProcessingController.cs#L19), [`ApiPostProcessingBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Posts/ApiPostProcessingBroker.cs#L14)).
  - Pipelines and sources: `"stages"` and `"discoveries"` ([`PipelinesController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L89) · [L102](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L102) · [L115](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L115)) and `"capabilities"`
    ([`ContentSourcesController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/ContentSourcesController.cs#L40)).
- Request bodies are Hosting records (`StartRunRequest`, `PausePipelineRequest`, `SetReadingPaceRequest`,
  `MergePostsRequest`), while the Client sends anonymous objects ([`ApiRunBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Runs/ApiRunBroker.cs#L19) · [L61](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Runs/ApiRunBroker.cs#L61) · [L70](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Runs/ApiRunBroker.cs#L70), [`ApiPostBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Posts/ApiPostBroker.cs#L30)).
  `SaveCaptureRequest` and `SubscriptionStateUpdate` already live in Abstractions.
- `PostSearchRouteConstants.ContentSources` ([`Search/PostSearchRouteConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Search/PostSearchRouteConstants.cs#L7)) holds a source route under Search.
- Fix: put every route and query-parameter name in the owning `*RouteConstants`, used by controller and client alike
  (as `SubjectRouteConstants` already is). Move the four request records to Abstractions. Move the available-sources
  route into `ContentSourceRouteConstants`.

### 01-20 (low) `IStepContext` and `IContentSourceRequestLease` defaults silently weaken behavior

- Layer: `B/packages/Abstractions` (Steps).
- Where:
  - [`IStepContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Steps/IStepContext.cs#L37) `IsDestinationAllowed(...) => true` is the section-scoping gate.
  - [`IStepContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Steps/IStepContext.cs#L43) `AcquireRequestAsync` throws `NotSupportedException` at run time.
  - [`IStepContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Steps/IStepContext.cs#L19) · [L22](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Steps/IStepContext.cs#L22) give `Scope`/`Limits` `=> new()`.
  - [`IStepContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Steps/IStepContext.cs#L56) `RunOperationAsync => execute()`, which records nothing.
  - [`IContentSourceRequestLease.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Steps/IContentSourceRequestLease.cs#L19): the cooldown overload drops the cooldown.
- The one production implementation overrides every member ([`EngineStepContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/EngineStepContext.cs#L26-L61),
  [`Module/Capabilities/ContentSourceRequestGate.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Capabilities/ContentSourceRequestGate.cs#L62-L86)), so the defaults serve only test doubles. A new
  implementation that forgets one fails open.
- Fix: make these members abstract and let the test doubles implement them. Keep defaults only where they declare a
  real optional capability (`IStepBroker.OperationKeys`, `ShouldResumeAfterRateLimit`).

### 01-21 (low) Duplicate and mis-scoped read members; brand prefix; no `Async` suffix

- Layer: `B/packages/Abstractions` (Reads, Posts).
- Duplicate read: `IScfdReadBroker.GetPostById` ([`Reads/IScfdReadBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Reads/IScfdReadBroker.cs#L13-L14)) is `IPostBroker.GetPostAsync`. The
  Module delegates ([`ModuleScfdReadBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Search/ModuleScfdReadBroker.cs#L16-L17)), and both Client calls hit
  `PostRouteConstants.ById`.
- `IPostBroker` mixes operator ingestion and merge (`SaveCaptureAsync`, `ObserveLinkAsync`, `MergeAsync`,
  `UnmergeAsync`, which answer 403 for every tenant) with consumer reads (`Posts/IPostBroker.cs`).
- Naming: `IScfdReadBroker` breaks the no-brand-prefix rule (.NET naming § No brand / product prefix), as do
  `ScfdScopeConstants`, `ScfdClientOptions`, `ScfdHub` and `ScfdAccessRequirement`. `GetAllContentSources`,
  `GetPostById` and `SearchListings` lack the `Async` suffix every other broker member carries.
- Fix: one post read contract (`IPostReadBroker`: get, list, available sources) and one operator `IPostIngestionBroker`
  (capture, observation, merge, unmerge). Drop the brand prefix from type names, and give every async member `Async`.

### 01-22 (low) The wire mixes enum casings; SCFD keeps its own strict-enum converter family

- Layer: `B/packages/Abstractions` (Serialization and attributed models), and `B/tests/Contract` goldens.
- Casings on the wire today:
  - `PostLinkModel.LastCheckOutcomeType` is PascalCase ([`Posts/PostLinkModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Posts/PostLinkModel.cs#L39)); the golden shows
    `"lastCheckOutcomeType":"Present"` and `"StrongNegative"` (`B/tests/Contract/wod.event.v1/05-lifecycle.json`).
  - `LastCheckRunType` is snake_case (`:46`).
  - `HostHealthModel.LastChallengeType` is PascalCase ([`Runs/HostHealthModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Runs/HostHealthModel.cs#L19)).
  - Processed pass and use case are kebab-case ([`Sources/ContentSourceProcessedPostDetailsModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceProcessedPostDetailsModel.cs#L33),
    [`ContentSourceProcessedPostModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceProcessedPostModel.cs#L144)).
  - Everything else is camelCase, the only casing [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L985) states.
- Payload keys are inconsistent too: deadlines keep `kind` while media and links moved to `type` (golden `09-deadline`
  vs `13-image-copied`).
- The SDK has owned a strict enum converter since 11.0.10 (`StrictStringEnumJsonConverter`, used by
  `AddControllersWithSdkJson`). `B/packages/Abstractions/Serialization/*` re-implements it plus casing variants.
- Fix: camelCase every enum value on the wire, and regenerate the goldens with a `refactor!` change-log line
  (tests/Contract § Wire changes). The casing converters then go away. Record extracting `EnumNameListConverter` and
  per-property strictness to the SDK (Prototype: build here, record the extraction).

### 01-23 (low) Dead and unreachable surface

- Layer: Abstractions, Client, Hosting.
- `RegistrationRouteConstants.TenantIdParameter` has no reader ([`Registration/RegistrationRouteConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Registration/RegistrationRouteConstants.cs#L21-L22)).
- `ScfdDataHttp`'s `unwrapped` parameter has no caller (01-17).
- `PipelinesController.OperatorPacing` is unused ([`PipelinesController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L128-L130);
  the live copy is [`PipelinesRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Registration/Handlers/PipelinesRequestHandler.cs#L25)).
- The tenant scopes `links:submit` and `entries:write` guard no route, policy or handler, yet a key can be issued with
  them ([`Tenants/ScfdScopeConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/ScfdScopeConstants.cs#L27-L31) · [L42](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/ScfdScopeConstants.cs#L42), [`Tenants/Enums/ApiKeyScopeType.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/Enums/ApiKeyScopeType.cs#L32-L37), and the fe mirror).
- `DeliveryEventType.PipelineRun`, `PipelineHealth` and `PostRelisted` have no producer
  ([`Delivery/Enums/DeliveryEventType.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/Enums/DeliveryEventType.cs#L26-L34) · [L49-L52](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/Enums/DeliveryEventType.cs#L49-L52)).
- Fix: delete them. A reserved wire value comes back with its producer.

### 01-24 (low) Domain duplicates SDK paging constants and keeps three post-kind enums

- Layer: `B/packages/Domain`.
- Paging: [`Pagination/Constants/PaginationConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Domain/Pagination/Constants/PaginationConstants.cs#L7-L13) re-declares `FirstPageIndex` and `MinPageSize`, which the
  pinned SDK owns (`WoD.Sdk.Beta.Be.Web.Contracts.Paging.PagingConstants`, since v11.0.10). [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L320) marks the
  extraction done. The remaining values (`DefaultPageSize = 5`, `MaxPageSize = 500`) are search-specific.
- Post kinds: `PostSearchHitType` repeats `Extraction/PostType` plus `Unknown`, and `PostSearchType` repeats it plus
  `None`/`Unsure`.
- Fix: read the SDK constants, and rename the search pair to `PostSearchConstants`. Use `PostType?` for a hit's kind,
  and compose the tags' subject types as a separate filter axis (lego grain § Floor, orthogonal axis).

### 01-25 (low) Naming leftovers: harvest, State, and the comment budget

- Layer: Hosting, Abstractions.
- `harvest`: the policy names `harvest:*` ([`Registration/Access/AccessPolicies.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Access/AccessPolicies.cs#L7-L19)); the schemes `HarvestApi` and
  `HarvestService` (`HostConfiguration.Extensions.cs:30`, [`ScfdServiceAccessOptions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Access/ScfdServiceAccessOptions.cs#L11)); the data-protection app
  name `harvest-…` ([`HostConfiguration.Identity.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.Identity.cs#L37)); `IdentityResource = "harvest"`
  ([`Tenants/ScfdScopeConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/ScfdScopeConstants.cs#L49)). The last is registered in Identity, so it renames with Identity's registration.
- State vs Status: `IDeliveryBroker.SetStateAsync(..., SubscriptionStatus state)`, `SubscriptionStateUpdate`,
  `DeliveryRouteConstants.State` and the route `/state` break naming § Classification names (State -> Status).
- Comment budget: 11 doc lines exceed the 120-character budget of comments-to-docs. Examples:
  [`Tenants/ApiKeyModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/ApiKeyModel.cs#L17), [`Sources/ContentSourceRegistration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceRegistration.cs#L7) · [L14](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceRegistration.cs#L14), [`Sources/CapabilityPolicy.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/CapabilityPolicy.cs#L12),
  [`Sources/IContentSourceOverviewBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/IContentSourceOverviewBroker.cs#L26), [`Extraction/ListingFieldInput.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Extraction/ListingFieldInput.cs#L437).
- Fix: rename in one pass (Prototype). The Identity resource moves with its registration.

---

## Doc drift

### 01-9 (high) contract.md § Access describes tenant-private pipelines and sources that no longer exist

- Where: [`architecture/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L95-L98) · [L100-L101](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L100-L101), which say "edits its own private pipelines and their
  stages; the pool is 403 (404 on `/stages`) and foreign pipelines are 404" and "the pool and its own tenant's;
  another tenant's is 404". Also [L263](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L263) ("a pipeline of an accessible container") and [L399](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L399) ("of the subscription's
  container").
- Code: pipelines carry no tenant (`B/packages/Abstractions/Pipelines/PipelineModel.cs`), and a tenant PUT on a pool
  pipeline is 200 (E2E [`TenantContentSourceAccessTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/TenantContentSourceAccessTests.cs#L81)). The doc contradicts itself: `:269` says "runs, posts
  and host queues read from the one shared pool".
- Fix: rewrite § Access from the controllers' policies and handlers, after 01-16 decides operator-only. Also list
  `GET api/subscriptions` (`AnyCaller` plus the handler's `subscriptions:manage` or session `events:read`),
  `GET api/content-sources/{id}/capabilities` (any caller), `GET|PUT api/content-sources/catalog[/{key}]` (operator) and
  `GET api/posts/{id}/processing` (`posts:read`).

### 01-10 (medium) contract.md still has permission, approval and the pre-rename state vocabulary

- Pipeline status: `:24` says `pendingApproval` and "denied source". `PipelineStatus` is
  `Proposed|Active|Paused|Archived` (`Pipelines/PipelineStatus.cs`).
- Permission: `:30-31` (`permission` open), `:56-65` ("without changing permission"; an `isPaused` source-management
  route; no route writes a source's state, per CLAUDE.md 2026-12-14), `:605`, `:613` ("open/granted permission") and
  `:620-621,633-634` (`contentSourceState`, `permission`). `ContentSourceOverviewModel` has `status` and
  `contentSourceStatus`, and no permission ([`Sources/ContentSourceOverviewModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceOverviewModel.cs#L37-L40)).
- Labels: `:985` uses `ownFetch` and `pendingApproval` as its example labels.
- Source fields: `:38` names `type`; the wire key is `platformInstanceType` ([`Sources/ContentSourceModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceModel.cs#L19)).
- Details kinds: `:625` names `DetailsKinds`; the code is `DetailsTypes` ([`Sources/ContentSourceCollectionSelection.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceCollectionSelection.cs#L14)).
- Header `*Last updated: 2026-12-10*`, though the file changed on 12-14 (`cb571b81`).

### 01-11 (medium) The engine seams table points at the wrong package and namespaces

- Where: [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L5-L6) ("Everything in `packages/Abstractions`… Interfaces and models only"), [L126](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L126) ("Every type
  references the BCL and the kernel only") and [L128-L143](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L128-L143) (namespaces `Fetching`, `Readers`, `Capabilities.Fetching`,
  `Capabilities.Challenges`, `Capabilities.Rendering`; `LinkRoleType` under `Posts`; "inline in `Module/Capabilities/`").
- Code: since 2026-12-10, `IFetchClientFactory`, `IFetchTransportFactory`, `IChallengeDetector`, `IBrowserRenderer`,
  `ICaptureReader`, `Capture`, `FetchOutcomeType`, `LinkSignalType` and `LinkRoleType` live in
  `B/sources/Collection.Abstractions` under `WoD.Sdk.Beta.Be.Scfd.Collection.{Fetching,Readers,Challenges,Rendering}`.
  Abstractions references ECA, Collection, Delivery and AI contracts ([`WoD.Sdk.Beta.Be.Scfd.Abstractions.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/WoD.Sdk.Beta.Be.Scfd.Abstractions.csproj#L15-L20)).
- The same stale claim appears in [`file-references.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.claude/rules/file-references.md#L59) ("the step-broker and capability seams,
  `Capture`") and [`architecture.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L11) · [L31](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L31). `delivery/Abstractions` appears in neither
  CLAUDE.md § Structure nor the file-references project table.
- Coverage gaps: contract.md omits `IPostProcessingBroker`, `IContentSourceCatalog`/`IContentSourceCatalogRecords`,
  `IContentSourceSectionCatalog`, `IContentSourcePipelineValidator`, `ICaptureProcessor`, `ICaptureProcessTrace`,
  `IContentSourceRequestLease`, `IContentSourceRunLimitsResolver` and `IListingFieldMap` (grep count 0 each).

### 01-12 (medium) contract.md wire keys predate the 12-09 renames

- Selector match: `:474` writes `match: { selectorVersion, verdict, clauses }`; the wire is `verdictType`
  (golden `selector/01-match.json`).
- Media: `:790` writes `media [{ kind, … }]`; the wire is `type` (golden `13-image-copied.json`).
- Dates: `:795-796` write `starts`/`ends` `{ value, precision, certainty }`; the wire is `precisionLevel` and
  `certaintyType`.
- Deadlines: `:800` writes `precision`; the wire is `precisionLevel` (golden `09-deadline.json`).
- Discoveries: `:710` names the query `state`; the code and fe read `status`
  ([`PipelinesController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L117), [`fe-scfd/src/kit/CreateScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L568)); [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L238) repeats `state`.
- Nulls: `:985` says "nulls are omitted", true of API models but not of the `wod.event.v1` payload. Every golden
  writes explicit nulls (`ends`, `kind`, `media[].hash/width/height/role`), and `:792` itself relies on
  `fileRef: null`. Scope the rule to API models.

### 01-13 (low) Container, family and handle leftovers in contract XML docs and runtime messages

- Abstractions XML docs:
  - Registration: [`Registration/IRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Registration/IRegistrationBroker.cs#L65-L67) · [L96-L98](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Registration/IRegistrationBroker.cs#L96-L98) ("a container's sources, by family and handle";
    "`NotFound` for an unknown container", for parameterless methods; the order is by key) and
    [`Registration/RegistrationRouteConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Registration/RegistrationRouteConstants.cs#L21).
  - Sources: [`Sources/ContentSourceRouteConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceRouteConstants.cs#L6) · [L9](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceRouteConstants.cs#L9) ("read with `containerId`"),
    [`Sources/IContentSourceOverviewBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/IContentSourceOverviewBroker.cs#L11) · [L13](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/IContentSourceOverviewBroker.cs#L13) · [L54](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/IContentSourceOverviewBroker.cs#L54), [`Sources/ContentSourceHealthModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceHealthModel.cs#L4) · [L7](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceHealthModel.cs#L7) ("the source's
    handle") and [`Sources/CatalogContentSourceModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/CatalogContentSourceModel.cs#L36).
  - Posts and reads: [`Posts/IPostBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Posts/IPostBroker.cs#L16) · [L18](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Posts/IPostBroker.cs#L18), [`Posts/IPostProcessingBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Posts/IPostProcessingBroker.cs#L8), [`Posts/PostDuplicateModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Posts/PostDuplicateModel.cs#L5),
    [`Reads/IScfdReadBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Reads/IScfdReadBroker.cs#L10) · [L13](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Reads/IScfdReadBroker.cs#L13) and [`Runs/IRunBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Runs/IRunBroker.cs#L27).
  - Subjects: [`Subjects/ISubjectsBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Subjects/ISubjectsBroker.cs#L24) · [L53](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Subjects/ISubjectsBroker.cs#L53).
  - Delivery: [`Delivery/ISubscriptionPreviewBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/ISubscriptionPreviewBroker.cs#L5), [`Delivery/SubscriptionSelector.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/SubscriptionSelector.cs#L32) · [L49](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/SubscriptionSelector.cs#L49),
    [`Delivery/SubscriptionType.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/SubscriptionType.cs#L15) and [`Delivery/DeliveryRouteConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/DeliveryRouteConstants.cs#L9).
  - Extraction: [`Extraction/IPostExtractor.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Extraction/IPostExtractor.cs#L11) ("the source family").
- Runtime messages: [`Subjects/SubjectErrors.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Subjects/SubjectErrors.cs#L14) · [L17](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Subjects/SubjectErrors.cs#L17) ("in this container", "a different container").
- Hosting summaries: [`RunsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L20) · [L81](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L81) · [L134](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L134), [`PipelinesController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L40) · [L57](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L57) · [L73](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/PipelinesController.cs#L73),
  [`ContentSourcesController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/ContentSourcesController.cs#L21) · [L53](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Controllers/ContentSourcesController.cs#L53), [`PostsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Posts/Controllers/PostsController.cs#L22) and [`SubscriptionPreviewController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Delivery/Controllers/SubscriptionPreviewController.cs#L15).
- Goldens doc: [`Contract/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Contract/contract.md#L147-L148) ("one container").
- Fix: say "the pool", or drop the clause.

### 01-14 (low) Package READMEs and csproj descriptions

- Abstractions README:
  - `:16` lists a `Containers` namespace and "posture switches".
  - `:20` says the publisher spec comes "from `Sources.Abstractions`"; it is ECA `Eca.Abstractions.ToExtract`.
  - The namespace table lacks `Reads`, `Search` and `Serialization`.
  - `:53` names the query parameter `needsAttention`; it is `isAttentionNeeded`, and `from`/`to` are missing.
- The Abstractions csproj comment says "the Sources … contracts".
- Client README `:50,53,58`: "containers, sources and their groups", "container-scoped host health", "a visible container".
- Hosting README `:4`: "The generic service and the source host"; the hosts are `Scfd.Api` and `Scfd.RealEstate.Api`.
  Its § Access policies omits `harvest:any-caller`, `harvest:tenants-read` and `harvest:manage-storage`.
- Domain csproj Description: "search and source collection"; it holds no collection type.

### 01-15 (low) The golden change log is out of order, and `wod.post.v1` has no pages

- [`Contract/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Contract/contract.md#L103) (a 2026-12-06 entry between 12-05 entries) and [L128](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Contract/contract.md#L128) (a 2026-12-06 entry after
  2026-11-10) break the newest-first order the log otherwise keeps.
- `:134`: "`wod.post.v1`: no golden pages yet", though Haven consumes `wod.post.v1`, including `post.extracted` with
  `extras.listingAi` ([`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L892-L980)). See 01-M2.

---

## Missing tests

- 01-M1 (medium) `IPostProcessingBroker` has no conformance suite, no fake, and no test of its Client form.
  `ApiPostProcessingBroker` (`B/packages/Client/Posts/ApiPostProcessingBroker.cs`) is never exercised; only Module
  integration tests call the broker. Tier: `packages/Testing` conformance over Module, Client and a fake.
- 01-M2 (medium) `wod.post.v1` has no golden pages. Haven's wire (`post.new`, `post.changed`, and `post.extracted` with
  `extras.listingAi`, the `extras.listing` projection, `links[].sourceFields`) is unpinned. Tier: E2E,
  `tests/Contract/wod.post.v1/` written and checked like `EventContractPagesTests`.
- 01-M3 (low) Client failure parity. Unit tier: a timeout on `ApiRegistrationBroker` (01-1). Conformance tier:
  `RunBrokerConformance` asserts `Metadata["messageKey"] == RunErrors.PageTokenInvalidKey` on every form (01-3).
- 01-M4 (low) An unknown `SubscriptionDeclaration.Schema` and `SubscriptionPreviewRequest.Schema` is refused with
  `Validation` (01-2). Tier: `PostDeliveryBrokerConformance` and `SubscriptionPreviewConformance`.
- 01-M5 (low) Pin the decided tenant policy on pool pipelines (01-16): a tenant key's PUT, stage save, pause, start and
  cancel on a pipeline another tenant's subscription follows. Tier: E2E (`EngineAccessTests`).
- 01-M6 (low) `ScfdHttp.WithCredentials` order: `AddScfdRunClient()` before `AddScfdClient(Identity)` fails fast, or
  still attaches the token (01-17). Tier: unit (`ScfdClientIdentityTests`).

---

## False positives

- `POST api/content-sources` answers 404 rather than 405, as [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L94) says. Asserted by
  [`RegistrationEndpointTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/RegistrationEndpointTests.cs#L97-L104).
- `wod.event.v1` keeps its id across breaking renames. This is the deliberate Prototype rule
  ([`Contract/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Contract/contract.md#L71-L79)): consumers pin the pages by tag and commit, and a version bump or alias would be
  the shim the stage forbids.
- An old cursor's `wod.event.v1` payload can differ in bytes after a release, because the event projection re-renders
  through the current mapper at pull time. This is documented in [`delivery.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/delivery.md#L46); the
  `EventId` and `ItemId` stay stable, and consumers dedupe on them.
- Stored documents written before 080 keep their old JSON keys. Documented as "a store holding documents resets them"
  ([`080-enum-member-names/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/080-enum-member-names/Apply.sql#L7-L8)).
- `CallerResolver`'s API-key path checks no revocation, expiry or tenant status. Authentication already admits only
  live keys of active tenants ([`ModuleApiKeyRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiKeys/ModuleApiKeyRepository.cs#L29-L35)).
- The run hub sends every run to every `pipelines:read` connection. This matches REST, where any `pipelines:read`
  caller reads any pool pipeline's runs ([`RunsRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Runs/Handlers/RunsRequestHandler.cs#L117-L118)). The policy itself is 01-16.
- `ApiDeliveryBroker.SetSelectorAsync`'s `UpdatedBy` is overwritten by the host. Intended: the host attributes the
  writer ([`SubscriptionsRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Delivery/Handlers/SubscriptionsRequestHandler.cs#L71)).
- `IDeliveryBroker.ListSubscriptionsAsync(null)` returns everything in Module but the caller's tenant over HTTP. Caller
  scoping is the HTTP form's job ([`SubscriptionsRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Delivery/Handlers/SubscriptionsRequestHandler.cs#L33-L36)).
- `using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;` with only a `.Models` child namespace compiles: a parent namespace
  exists implicitly. It is merely redundant.

---

## Checked, nothing found

- The post-source -> content-source rename in Abstractions, Client, Hosting, Domain and the goldens: no `PostSource`,
  `postSource`, `post-source`, `PostPublisher` or `SourceGroup` remains (grep).
- Subjects HTTP parity: every route and parameter comes from `SubjectRouteConstants` on both sides, and the enum query
  values match (`ApiSubjectsBroker.cs`, `SubjectsController.cs`).
- Sources overview, summary, posts, processed and revisions routes: the client and controller share the constants
  (`ApiContentSourceOverviewBroker.cs`, `ContentSourceOverviewController.cs`).
- The run page query (`pipelineId`, `isAttentionNeeded`, `from`, `to`, `pageToken`, `pageSize`) binds identically on
  both sides ([`ApiRunBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Runs/ApiRunBroker.cs#L30-L53), [`RunsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L62-L79)).
- Real-estate search: the query keys built by `PostSearchQueryRoute.Build` match `PostSearchParameters` property names.
- Client Identity option validation ([`ScfdClientServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/ScfdClientServiceCollectionExtensions.cs#L50-L62)) and the `ScfdClientIdentityOptions`
  copy.
- Hosting startup order (`HostConfiguration.cs`): migrate or verify before serving; the open paths are
  `/api/system/status` and `/api/console/access` (both `[AllowAnonymous]`); the hub is guarded by key and
  `pipelines:read`.
- Service-token access: issuer and audience validation, grant loading and scope mapping (`ScfdServiceAccessOptions.cs`,
  [`CallerResolver.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Access/CallerResolver.cs#L87-L110)).
- Conformance reach: Registration, Run, PostDelivery, SelectorDelivery, SubscriptionPreview, ScfdRead, Sources overview
  and Subjects each run against Module and Client (and the fake where one exists). The only gap is `IPostProcessingBroker` (01-M1).
- Goldens: the manifest names every file. The missing `02` and the `11-estimated` numbering are explained
  ([`Contract/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Contract/contract.md#L15-L16)), and no old key name remains in any page.
- The `{ data }` envelope and the pull page `{ data: { data, next, hasMore } }`: they match `DataEnvelope` and the goldens.
