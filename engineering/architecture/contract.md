# wod-sdk-beta.scfd — Contract

*Last updated: 2026-12-29*

> `packages/Abstractions`, with the fetch and reader seams of `sources/Collection.Abstractions`: the registry broker every
> form implements, and the seams the engine and source readers build against. Interfaces and models only — no DI, options
> or I/O. Rules: wod-ws/conventions/development/capability-forms.md § Contract. The source host's own routes:
> § Source host.

---

## Registration

`IRegistrationBroker` (`Registration`) — tenants, their API keys, sources and their publishers, and pipelines.

| Member | Returns | Failures |
|---|---|---|
| `RegisterTenantAsync(TenantRegistration)` | `TenantModel`; slug trimmed and lowercased | `Validation` slug or name · `Conflict` taken slug |
| `GetTenantAsync(id)` · `GetAllTenantsAsync()` | the tenant · every tenant by slug | `NotFound` |
| `IssueApiKeyAsync(tenantId, ApiKeyIssue)` | `IssuedApiKeyModel`: the secret once, `hv_` + 32; only its SHA-256 is kept | `NotFound` tenant · `Validation` name, operator or unknown scope, past expiry |
| `GetApiKeyAsync(keyId)` · `GetAllApiKeysAsync(tenantId)` | metadata and prefix, never the secret | `NotFound` |
| `RevokeApiKeyAsync(tenantId, keyId)` | the key, revoked; idempotent | `NotFound` when the tenant holds no such key |
| `GetContentSourceAsync(id)` · `GetAllContentSourcesAsync()` | one · by key | `NotFound` |
| `GetAllContentPublishersAsync()` | the pool's publishers, by name, each with its `key` | |
| `DeclarePipelineAsync(PipelineDeclaration)` | `PipelineModel` with its schedule rows; `active`; without a name it takes its declared section's (`Afisha · Theatre`) | `NotFound` source · `Validation` name, scope, schedules, step overrides, limits, processing setup · `Conflict` same `(source, scope key)` |
| `GetPipelineAsync(id)` · `GetAllPipelinesAsync()` | one · oldest first | `NotFound` |
| `UpdatePipelineAsync(id, PipelineUpdate)` | replaces name, full scope and schedules; sets each limit `Limits` states and keeps the rest; retains IDs/history, lifecycle and queued plans; omitted kinds disabled | `NotFound` pipeline · `Validation` as declaration · `Conflict` duplicate scope, another scope for a declared target |

- URL form: registration stores a source URL's `AbsoluteUri`. `ContentSourceValidator` takes an absolute http or https URL
  with a host, no user name and no fragment, at most `MaxUrlLength`. The exact forms are checked by a package's own tests
  (`content-source-spec`, below): the URL equals its `AbsoluteUri`, a website names a DNS host, and each platform has one
  address shape (`https://t.me/{channel}`, lowercase, 4-32 of `[a-z0-9_]` starting with a letter;
  `https://www.instagram.com/{account}/`). The scope key is `*` for the whole source, else the normalized URL (sorted query,
  no fragment) and the parameters sorted by name, after `path:` for a path-restricted scope.
- `PipelineModel.targetKey` is the key of the declared target the pipeline collects; null for a pipeline no plan declared.
  `ScheduleModel.turnedOffAtUtc` is when an operator turned the schedule off; null when no operator did. `PUT
  /api/pipelines/{id}/stages` sets it for every stage it saves off, `PUT /api/pipelines/{id}` only for a row that was on. No
  setup verb and no stage seed turns such a schedule on. `packages/Module/Registration/registration.md`.
- A new source obeys robots and takes the configured model processing mode (below); a ban or a takedown is one row's
  update.
- No contract member, client call, route, verb or console form registers a source (removed 2026-12-06): only the startup sync
  writes publishers, sources and categories, from the content packages the host loads, through the repositories'
  `UpsertRangeAsync`. A source spec's `ContentPublisherKey` is required and the sync stores the source only under the
  publisher its package stored in the same sync (`PublisherNotStored` otherwise); a changed publisher, platform or URL on a stored key
  and an address another key holds fail the whole sync (`Conflict`). A content source names no check policy (decided 2026-12-09).
  Setup verbs and routes look the stored source up by key among the sources the host's last sync accepted. Tests seed
  through the Testing package's `IContentSourceDeclarer`.
- `ContentSourceModel` carries the source's `key`, `name` (required), `platformInstanceType`, `url` and `readMethod`. The
  unique keys are `key` and `(platformInstanceType, url)`. Link order is live first, newest, then id.
- Every source has a publisher: `ContentSourceModel.contentPublisherId` is always set and no update clears it. A package
  names its publisher (`../development/source-catalog.md` § Every source has a publisher).
- The declaration gates run in the package's own tests, not at run time: the Testing package's
  `ContentSourceRegistrationChecks` holds `robots-ignore` (every declaration keeps `RobotsPolicyType` at Obey; no operator waives it),
  `capability-policy` (the shape of a capability policy), `model-processing-mode` and `content-source-spec`, and each failure names the
  source key and the rule: `The content source 'olx_uz_source' breaks the declaration rule 'robots-ignore': ...`. The sync's
  range validators and the database keep the key, URL, read method and retention class checks. A sync seeds a new source's
  settings with `robotsPolicyType` obey, the standard retention class, an empty capability policy and the mode of
  `Scfd:ContentSources:DefaultModelProcessingMode` (`off` unless set).
- `modelProcessingModeType` (`ModelProcessingModeType`): `off` sends nothing to a model; `manual` queues nothing on
  its own, but a re-run naming posts or listing sources, an eval item or a Post Content Processing stage started by hand may; `auto` also queues on
  every write and lets scheduled Post Content Processing stages run. `ContentSourceModel.isAiAllowed` stays on the wire, true unless the mode is
  `off`; a test declaration states the mode, and its `isAiAllowed` only reads it. A stored run that holds the switch without the
  mode reads as `auto` or `off`; a stated mode wins over the switch, whatever the property order.
  A post takes the strictest mode of the sources supplying its title and text (`../development/ai-operations.md`).
- An operator pauses pipelines, never a source: `ContentSourceStatus` says whether the source answers, and holds no pause. While
  a source is not `active`, the scheduler queues nothing, a manual start is refused (`Forbidden`) and the work of its runs,
  started or not, stays queued; stopping one still cancels it. The setup mode change takes no scheduler lock. A challenge, block or rate limit pauses the host or its lane (`scfd.host_state`,
  `scfd.host_lane`), never the source, and holds every run's work, a started run's included, until the pause ends.
  `ScfdEngine.UnpauseHostAsync` (the `pipelines unpause-host` host verb) is a Module-only operator write, not an
  `IRunBroker` member: under the host's fetch lock and the scheduler lock it clears a host's lane pauses and failure
  streaks and its `host_state` pause, and returns the old values.
- Schedules: at most one row per work kind: `capture` · `postPreviewCapture` · `postFollowUpCapture` ·
  `postContentProcessing` · `refresh` · `check` · `metrics` (a sweep is three rows);
  `interval` at least the kind's minimum (`PipelineConstants.MinIntervalFor`: Post FollowUp Capture 15 s, every other
  kind 5 min), `cron` five or six fields, `adaptive` min and max, IANA zone (default `Asia/Tashkent`), optional
  daily window. `nextDueAtUtc` stays null until the scheduler computes it.
- Step overrides and capability policies set a step's lane and monthly cap (never negative); a policy adds the source's
  monthly cap. Step keys and lanes match `StepConstants.KeyPattern`.
- `DeclarePipelineAsync` limits: `pageSize` asks 1 to 1,000 items per provider page, within the source's supported page
  size; the adapter supplies defaults for omitted limits.

| Form | Implementation | Wire |
|---|---|---|
| 1 | `ModuleRegistrationBroker` (Module) | in process, over the `scfd` registry tables |
| 2/3 | `ApiRegistrationBroker` (Client) | `RegistrationRouteConstants` routes, `{ data }` envelope, key in `X-Api-Key`; 400 and 422 → `Validation`, 401, 403, 404, 409, else `ExternalUnavailable` |
| fe | `createRegistryClient` (`fe-scfd/kit`) | the read routes: sources, pipelines |

- Conformance: `RegistrationBrokerConformance` (`packages/Testing`) runs against the module, the client (in-process
  host, or `CONFORMANCE_BASE_URL` with `CONFORMANCE_API_KEY`) and `FakeRegistrationBroker` — `tests/Scfd.Tests.Conformance`.

---

## Access

| Route | Policy | A tenant key sees |
|---|---|---|
| `api/tenants` · `api/tenants/{id}/api-keys` · `api/api-keys/{id}` | `tenants:manage` | nothing (403) |
| `GET api/content-sources` | any live key | the one shared pool (no route registers a source: `POST api/content-sources` answers 404) |
| `POST api/pipelines` | operator only | nothing (403), even with `pipelines:manage`; it still reads pipelines |
| `PUT api/pipelines/{id}` (`limits` included) · `PUT api/pipelines/{id}/stages` · `POST api/pipelines/{id}/pause` | operator holding `pipelines:manage` | nothing (403) |
| `POST api/runs` · `POST api/runs/{id}/cancel` | operator holding `pipelines:run` | nothing (403) |
| `GET api/pipelines` | `pipelines:read` | every pipeline of the shared pool |
| `PUT api/content-sources/{id}/reading` | `harvest:manage-sources`: `sources:manage` held by the operator | nothing (403), a browser session's `sources:manage` included |
| `GET api/content-sources/overview` · `GET api/content-publishers` · `GET api/content-sources/{id}/summary` | `pipelines:read` (no `sources:read` exists) | the shared pool; an unknown source is 404 |
| `GET api/content-sources/{id}/posts` · `POST api/content-sources/{id}/processed/query` · `GET api/content-sources/{id}/processed/{postId}` · `GET api/posts/{id}/revisions` | `posts:read` | sources and posts of the shared pool; an unknown one is 404 |
| `GET api/subjects` · `api/subjects/{id}` · `api/subjects/{id}/posts` · `api/subjects/calendar` · `api/subjects/events` | `posts:read` (no `subjects:read` exists) | every subject of the pool|
| `GET api/content-sources/available` | `posts:read` | available registered sources and their publishers |
| `GET api/posts/{postId}` | `posts:read` | the canonical post and its links |
| `GET api/subscriptions` · `GET api/subscriptions/{id}` · `GET api/subscriptions/{id}/events` | `events:read`; the list also `subscriptions:manage` | its own tenant's subscriptions; naming another tenant, or its subscription, is 404 |
| `PUT api/subscriptions/{id}/selector` · `PUT api/subscriptions/{id}/state` · `POST api/subscriptions/preview` | `subscriptions:manage` | its own tenant's subscriptions (a preview names the caller's own tenant); another tenant's subscription is 404 |

- Keys: Identity.Auth `Identity/ApiKeys` (`ApiKey` scheme, no local pass); `/api/system/status` stays open.
- The operator key (`Scfd:Operator:ApiKey`, `ScfdModuleOptions.OperatorApiKey`) is an SCFD-shaped secret that holds
  every scope and no tenant; operator access is off when it is empty; it comes from a host file or the vault, never from
  a settings file in the repository. Tenant keys hold `ScfdScopeConstants.TenantScopes` only.
- A tenant key is live while it is unrevoked, unexpired and its tenant is active; the operator key is never touched by it.
- Optional browser sessions use Identity.Client's BFF and an explicit organization-to-tenant binding. Granted
  `harvest:{scope}` permissions become SCFD scopes, excluding `tenants:manage` even for organization owners.
- Bound sessions can read their own tenant metadata. They cannot issue keys, create tenants, register or change
  sources, write the shared pool or read a foreign tenant. Existing tenant API-key restrictions in the table remain unchanged.
- Cookie writes require the session-bound `X-Csrf-Token`. An explicit service credential selects API-key auth even
  when invalid; a cookie cannot rescue an invalid key. API calls return 401/403 rather than an HTML sign-in redirect.
- The anonymous `/api/console/access` probe describes mode and authorized visibility without returning credentials.
- Post search requests, evidence and provider setup are described in [Search](../codebase/scfd.backend-services/packages/Module/Search/search.md).

---

## Engine seams

`packages/Module` and `sources/Collection` implement these; the named source readers under `sources/` implement the step
contract.

| Seam | Namespace | Implemented by | Called by |
|---|---|---|---|
| `ISourceAdapter` → `AdapterDescriptor` (`StepDescriptor`, plans per `WorkType`, optional `ContentSourceMediaHosts` for image domains beyond the source's own host) | `Steps` | `Module/Readers` (generic adapters) · `sources/*` (named sources) | Engine |
| `IContentSourceConfigurationProvider` → `ContentSourceConfigurationModel` | `Sources` | Optional adapter metadata: scope schema and local readiness | Authorized source-capabilities API and shared UI |
| `IStepBroker.ExecuteAsync(StepItem, IStepContext)` → `StepResult` | `Steps` | the same adapters, one broker per step | Engine |
| `IStepContext` (`ResolvedPlan`, `Observe(StepSignal)`) | `Steps` | `Module/Engine` | step brokers |
| `StepRequirements` (`RenderNeedType`, `MinDelay`) | `Steps` | vocabulary | adapters, Engine |
| outcomes: `FetchOutcomeType` · `LinkSignalType`, `LinkObservation` · `RunReasonType` | `Collection.Fetching` · `Collection.Readers` · `Runs` | vocabulary | adapters, Engine, Posts |
| `IFetchClientFactory` — direct clients, one user agent, an optional cookie jar | `Collection.Fetching` | `SourceFetchClientFactory` (`sources/Collection/Fetching`) | Engine |
| `IFetchTransportFactory` → `IFetchTransportLease` | `Collection.Fetching` | direct default; explicit route/session providers in `sources/Integrations` | fetching policy handler, after pause gates |
| `IChallengeDetector` (`ChallengeProbe` → `ChallengeVerdict`: challenge, block or rate limit; `ChallengeType`) | `Collection.Challenges` | `sources/Collection` (generic) · adapters (their own) | step brokers |
| `IBrowserRenderer` | `Collection.Rendering` | declared, unbound; a step that needs it reports `capabilityUnavailable` | Engine |
| `ICaptureReader` → `CaptureReadResult` (`Capture`, `DiscoveredUrl`) over `FetchedDocument` | `Collection.Readers` | `Module/Readers` · `sources/*` | step brokers |
| `IPostExtractor` → `PostEnvelope` (`wod.post.v1`) | `Extraction` | `Module/Extraction` (`RulesPostExtractor`) | Engine |
| `PostStatus` · `LinkStatus` · `LinkRoleType` | `Posts` · `Collection.Readers` | `Module/Posts` over its tables | Delivery, console |
| `SubscriptionModel` · `DeliveryEvent` · `Enums.DeliveryEventType` · `CursorPage<T>` | `Delivery` | `Module/Delivery`, behind `IDeliveryBroker` | consumers |
| `ICaptureProcessor` over saved readings, its steps recorded through `ICaptureProcessTrace` | `Steps` | `Module/Engine` · `sources/Module` (rental terms) | Engine |
| `IContentSourceSectionCatalog` · `IContentSourcePipelineValidator` (optional) | `Sources` | named adapters; the generic one has sections too | Registration, Engine, Tagging, Extraction |
| `IContentSourceRunLimitsResolver` (optional) | `Steps` | the Telegram and Instagram adapters | Engine |
| `IListingFieldMap` (optional) | `Extraction` | listing adapters | `Module/Extraction` |
| `IContentSourceCatalog` · `IContentSourceCatalogRecords` | `Sources` | `sources/Module` · `Module/Catalog` | `Module/Catalog` · the product setups |
| `IPageFetcher` · `IFetchHtmlPrefixPolicy` | `Collection.Fetching` | `sources/Collection` · `sources/Olx` | step brokers, collectors |
| `ISourceCollectionBroker<TRequest>` | `Collection.Collection` | `sources/Collection` · `sources/Olx` | library consumers |

- A challenge, a block or a rate limit is a `FetchOutcomeType` the run records, and the host backs off. The generic engine
  never automatically retries through another route or submits a challenge. The source host may explicitly configure
  proxy/IP and supplied account-session leases, plus a source-aware challenge client. Provider failure never silently
  falls back to direct HTTP. Route secrets do not enter captures or delivery.
- A lease owns its client and account/IP reservation until disposal, including robots and allowed redirects. Leased
  sessions do not share cached bodies. A fixed proxy route's client is the exception: one guarded client, so one connection pool, serves
  the route's fetches for the process and is disposed with the factory, every per-fetch check still running; a route that
  leases its IP from a broker keeps a client for each lease. `IFetchTransportLease.IsRobotsCachedByRoute` lets a route with no session read each host's
  robots once. The direct factory remains the default.
- The renderer serves pages that show their content only through JavaScript, never a challenge.
- The schema in the SQL migrations is the shared seam between the module's folders; `packages/Module/Migrations/migrations.md`
  lists the files. Each folder maps the tables its lead doc names.
- `Capture.ContentProjection` drives the content hash; a capture row exists only when it changes.
- Source readers can retain their versioned native field envelope in page metadata's `sourceFields`; extraction
  preserves it under `PostEnvelope.Extras["source"]`. Original publisher labels use `SourceTags`, independently
  of the shared-vocabulary `Tags`. Source snapshots and mapped values are inspectable without executing native HTML.
- `Tags` also carries the Layer 1 `post-tags` answer, tier `SmallModel`, beside any mapped tags: `type:{subjectType}`
  (`event` · `listing` · `none`), `domain:{node}` for each IAB 3.1 node and its ancestors (`domain:style-fashion`,
  `domain:style-fashion/womens-fashion`), `topic:{slug}` (open English topics), `timeframe:{timeframe}` when the answer
  names one, version `post-tags@{promptVersion}`, score = the answer's confidence; `Extras["postTags"].titleEn` holds the
  English title. The taxonomy is IAB Tech Lab
  Content Taxonomy 3.1 (CC BY 3.0) minus `Events`, `Genres` and `Sensitive Topics`; `development/post-tags.md`.
  `PostLinkModel.SourceFields` exposes each link's latest native snapshot independently of merged mapped fields.
- `IFetchDestinationPolicy` optionally restricts a named source's initial and redirected page URLs before transport.
  Robots, host/network restrictions and refusal backoff still apply independently.
- `ILinkAvailabilityReader` optionally validates a known link's identity and source-specific unavailable markers.
  An inconclusive HTTP 200 becomes `Unrecognized` with no existence signal; ordinary HTTP-only sources keep their
  existing check behavior. Direct 404/410 and conditional 304 retain their transport evidence.
- Explicit schema.org Product nodes map to `PostType.Listing`, listed prices, seller and place without event dates
  or ticket semantics; the common rule version is `rules@5`.
- `IStepContext`: the engine builds one per claim; `Http` is a direct client under SCFD's user agent with no cookie jar,
  which the caller does not dispose. `RequestsLeft` is what the run's request budget leaves the step: a broker hands it to its
  fetch as `FetchRequest.MaxRequests`.
- Pacing, destinations and a source's model mode are never left to a default: `IStepContext` and
  `IContentSourceRequestLease` have none, nor does `ICaptureProcessor.IsAiRequired`.
  `InterfaceDefaultTests` names the defaults that remain.
- `IStepContext.AcquireRequestAsync` serves SDK or provider calls outside SCFD's already-paced HTTP client: it reserves one
  request under the resolved host's durable pace; the overload with a minimum gap returns a retry delay
  while the gate is waiting.
- `IStepBroker` never retries a challenge, a block or a rate limit: it returns the outcome, never throws for anything a
  host can answer, and the host gate backs off. A serial capture resumes after the host's rate-limit cooldown, and the
  run's duration budget then counts work attempts, not the time queued between them.
- `StepResult.CompletionReasonType` is an adapter's terminal item or page limit, set after it examines the response; the
  engine keeps the admitted captures before stopping; only `RunReasonType.ItemLimit` and `RunReasonType.PageLimit` are
  honored, for a successful or unrecognized response.
- `StepRequirements.MinDelay` is the least gap between the step's requests to one host; null uses the host's own pacing,
  and the longer of the two wins. `RenderNeedType` marks pages that show their content only through JavaScript. The
  engine sets the pipeline's own pacing from the stage's gap and parallel fetches; null keeps the host's.
- `ISourceAdapter`: `CanServe` says what an adapter can read, and a `SourceReaderBinding` which source it serves: one source by its
  key, or, for a shared reader, the sources of one read method that no binding names
  ([reader binding](../codebase/scfd.backend-services/packages/Module/Engine/engine.md#reader-binding)). Named adapters live under `sources/`, one project per source, reference `packages/Abstractions` and never
  `Scfd.Module`, and a host registers each in code.
- `AdapterDescriptor.Plans`: each work kind's plan is the step keys it runs in order, such as capture → `enumerate`,
  `detail`, `contact`, `media`, `extract`.
- Conformance: `SourceAdapterConformance` and `CaptureProcessorConformance` (`packages/Testing/Steps`) check an adapter,
  the brokers serving its steps and the registered processors against what the engine enforces at run time: the adapter
  can read its samples and shares its key with no other, unique pattern-valid step keys and lanes, defined work kinds, plans naming declared steps, a valid `SourceUrl` and `HostKey`,
  an Enumerate step behind a `PostPreviewCapture` plan and a non-optional Detail step behind a `PostFollowUpCapture` plan,
  a `Describe` that repeats itself (every step's key, role, optionality, lane and requirements, the address and the
  plans), the default processor and processor keys that fit the stage setting. Two cases guard against a repeated registration: one broker per declared step and unique processor keys. The suites call
  no processor, so a processor's `CanServe` and configuration validation are not covered. `tests/Scfd.Tests.Unit/Steps`
  runs them over the deployed host's registrations, and `DeployedStepCoverageTests` fails when a registered adapter or
  processor has no case.
- `ContentSourceMediaHosts`: a source that declares none copies only the images served from its own host, an Instagram
  source only those on Meta's CDN hosts. A declared set copies up to 20 images of a post at a two-second gap unless the
  adapter narrows it; it widens where a copy may come from and never relaxes the scheme, port, credential,
  public-address, redirect or size checks. Domains are registrable,
  lower-case, no scheme, no leading dot, and match the host or any subdomain.

---

## Store

- PostgreSQL 19, UTF-8, `pg_trgm`. `MigrateScfdOnStartupAsync` creates the database, refuses a server older than 19, a
  non-UTF-8 database or one without `pg_trgm`, applies the migration set `scfd` (history `scfd_migration_history`, own
  advisory lock), and refuses a database whose `show_trgm('привет')` is empty, or whose event feeds store transaction
  numbers its server has not reached (`engineering/deployment/deployment.md` § Local Compose).
  `VerifyScfdStoreAsync` refuses the same. Every migrate verb and start refuses a store an earlier release filled, before
  any write (`../deployment/deployment.md` § Start a new store).
- Tables live in the schema `scfd` with plain names, beside a Form 1 consumer's own
  (`packages/Module/Migrations/migrations.md` § Schema); constraint and index names are plain too (`pk_runs`). The
  module keeps its own keyed Npgsql data source and connection factory, keyed `scfd` like the migration set, because the
  migrator opens a set's connections from the factory keyed by the set's name. `scfd.captures` is monthly-partitioned with a default partition;
  `scfd.ensure_capture_partitions(n, time)` creates months ahead of SCFD's clock. `MigrateScfdOnStartupAsync` and, daily,
  the capture scrub keep three ready.
- `AddScfd` keys its data source, connection factory and migration set `scfd`, so they sit beside a host's own database
  and migrator; `MigrateScfdOnStartupAsync` runs before serving.
- Stage kinds are stored as snake_case text in the type columns and as camelCase tokens in a frozen run.
- The taxonomy seed holds 34 domains and their descendants, none of the three excluded tier-1 entries; every key is a
  slug path under an existing parent.

---

## Runs, posts and pull delivery

- `IRunBroker`: `StartAsync`, `GetAsync`, `GetAllAsync`, `GetAllByContentSourceAsync`, `GetAllStepsAsync`, `CancelAsync`,
  `SetPausedAsync`, `HostsAsync`, `SetReadingPaceAsync(contentSourceId, minDelayMs)` (1000–60000 ms on the source's
  host, returns its `ContentSourceHealthModel`). Routes: `api/runs`, `GET api/content-sources/{id}/runs`,
  `GET api/runs/{id}/steps`, `api/runs/{id}/cancel`, `api/pipelines/{id}/pause`, `api/hosts`,
  `PUT api/content-sources/{id}/reading`.
- `GetAllStepsAsync` (`GET api/runs/{id}/steps`) answers a `RunStepModel` per operation key over every attempt of the
  run, in the order the keys first started: `completed`, `failed`, `skipped`, `running` and `interrupted` count
  operations (one an ended attempt left open is interrupted); `input` and `output` sum what was measured, absent when
  nothing was; `elapsed` adds up the ended operations' durations; `finishedAtUtc` is absent while one runs. An unknown
  run is `NotFound`; a run without recorded operations answers none. Why a step failed stays on the attempt.
- `HostsAsync` (`GET api/hosts`) lists each host lane the work used with its queue and the pause in force: `pausedUntilUtc`
  is the later of the lane's pause and the host's (its pause or Retry-After), `pauseScopeType` (`host` or `lane`) says whose,
  with `pauseReasonType` and `pauseChallengeType`. The host's does not hold a lane whose open work is all Post Content
  Processing.
- `GetAllAsync(pipelineIds, limit)` (`GET api/runs?pipelineId&limit`, `pipelineId` repeated once per pipeline) returns the
  newest `limit` runs (1–200, the route's default 50) of each named pipeline, or of every pipeline when none is named:
  newest queued first over all, the run id breaking a tie. A read names at most 100 pipelines, a repeated id counted
  once (`Validation` above that). One unknown pipeline is `NotFound`, alone or among others, and the read answers no
  runs; a pipeline without runs adds none.
- `GetAllAsync` takes no `before` cursor: a source's run history pages through `GetAllByContentSourceAsync`.
- `GetAsync` (`GET api/runs/{id}`), `StartAsync` and `CancelAsync` fill `RunModel.sections`: a `RunSectionModel` per listing the
  run was asked to collect, with `url`, `categoryId` (the row of the listing the pipeline's selection names, else absent),
  `status` (`pending`, `read`, `stopped`, `refused`, `notReached`) and, when not read, `stopReasonType` and `fetchOutcomeType`.
  A listing whose address answers 404 or 410 is `stopped` with `gone`; its run still ends `completed`.
  List reads leave it absent, as does a run with no listing recorded.
- `GetAllByContentSourceAsync` (`GET api/content-sources/{id}/runs`) pages a source's runs across its pipelines by keyset, newest queued first
  (the run id breaks a tie). Optional `pipelineId`, `isAttentionNeeded`, `from` and `to`, `pageToken` and `pageSize`
  (default 30, clamped to 1–100). `from` and `to` are ISO-8601 instants (UTC `Z` or an offset, URL-encoded) of the
  half-open range `[from, to)`, either end open when left out; a range keeps the runs whose `finished_at` falls in it —
  the column the summary's `days` bucket stage runs by, so `from` and `to` a UTC day apart list the runs a grid day
  counts, plus the day's capture, check and refresh runs, which belong to no stage — and so drops active runs. `from`
  not before `to` is 400 `Validation`. `ContentSourceRunPage` carries `items`, `pageSize`, `nextPageToken` (absent on the last
  page), `totalCount` for the filters, the range included, and `counts` over the source's whole history (`all`,
  `needsAttention`, and per pipeline). A changed token is 400 `PageTokenInvalid`; an unknown source is 404.
  `RunModel.isAttentionNeeded` is `RunAttention.IsMatch`: failed, interrupted, or partial for a reason other than
  `pageLimit` / `itemLimit`.
- `RunModel.triggerType` (`scfd.runs.trigger_type`) names what queued a run: `manual` for `StartAsync` (a person's Post FollowUp Capture
  now), `schedule` when a schedule row fell due; `continuation`, `join`, `intake` and `link` are reserved. A reply from
  a service that predates the field reads as `manual`. The source overview's `lastPostFollowUpCapture` and each section's
  `lastRun` carry the same `triggerType`.
- `IPostBroker`: `SaveCaptureAsync`, `ObserveLinkAsync`, `GetPostAsync`, `GetAllPostsAsync`, `MergeAsync`, `UnmergeAsync`.
  Routes: `api/posts`, operator-only `captures`/`observations`, `api/post-merges`.
- `IPostProcessingBroker`: `GetAllAsync(postId, limit = 50, contentSourceId?)` reads a post's saved processing results.
  Route: `GET api/posts/{postId}/processing` (`posts:read`). `AddScfdPosts` registers it, and the client's
  `AddScfdDataClient`.
- `IDeliveryBroker`: `SubscribeAsync`, `GetSubscriptionAsync`, `GetAllSubscriptionsAsync`, `PullAsync`, `SetSelectorAsync`,
  `SetStateAsync`. Routes: `api/subscriptions`, `api/subscriptions/{id}/events`, `api/subscriptions/{id}/selector`,
  `api/subscriptions/{id}/state`.
- `POST api/subscriptions` subscribes a tenant to a pipeline, or with a selector to Layer 1
  tags and sources over the shared pool. A channel subscription equal to one the tenant holds and has not archived --
  the same pipeline, schema, filter and context -- answers `Conflict`.
- `GET api/subscriptions?tenantId&context.catalog` lists a tenant's own subscriptions, whatever their status, so a consumer
  finds its feeds with the key it reads them with. `context.catalog` keeps those whose context has exactly that `catalog`.
  Without `tenantId` an operator gets every tenant's; only an operator may name another tenant. The catalog filter is the
  route's: `GetAllSubscriptionsAsync` takes the tenant alone.
- Both subscription reads say how far behind the reader is. The answer of a write leaves these out:

  | Field | Meaning |
  |---|---|
  | `lastReadAtUtc` | when the tenant last pulled the log, to the minute; absent when it never did |
  | `pending` | the events after the furthest one a pull returned, which the next pull would start with; counted to 1,000 |
  | `hasMorePending` | whether more wait, so `pending` reads as "at least" |
  | `oldestPendingAtUtc` | when the first waiting event occurred; absent when none waits |

  A pulled event counts as read: SCFD never learns whether the consumer stored it. The position only moves forward, so a
  second reader or a replay from an old cursor leaves `pending` as it is. An operator's pull marks nothing. A pull whose
  mark cannot be written still answers, and a later one makes up for it.
- `ISubscriptionPreviewBroker`: `PreviewAsync`. Route: `api/subscriptions/preview`.

- all successful routes use the same `{ data }` envelope, including `{ data: { data, next, hasMore } }` for pull pages
- queueing joins an active run of the same pipeline and work kind; only active pipelines queue work
- runs, posts and host queues read from the one shared pool; only an operator starts, cancels or pauses
- subscription creation verifies the tenant; subscription reads and pulls require its owning tenant
- delivery carries a post as stored: a subscriber's feed is defined only by its subscription, and no link or field source is withheld from a tenant
- a pipeline subscription receives the posts its own pipeline found, then its section and filter decide. A pipeline finds a
  post when one of its capture, preview, follow-up, sweep, link or intake runs lists or reads one of the post's links;
  checks, refreshes and metrics find no stored link, only one that their own capture brings under a new key. Several
  pipelines may read one source, and each of them can find one post: every subscription gets it once
- a selector's pipeline ref takes the same posts, the ones that pipeline found; the section plays no part there
  (§ Evaluation)
- the write by which a pipeline first finds a stored post appends `post.new` (reason `ingest`) for its subscribers that
  never saw the post, the post unchanged or not, and the post's stored listing answer after it (§ Listing delivery); a
  later write of any kind reaches every subscription that holds the post
  or whose pipeline found one of its links. A link moved by a merge or an unmerge takes its pipelines with it. The same
  write judges the post again for the selectors that name the pipeline
- a capture an operator imports without a run counts for every pipeline of its source, one declared later included, until
  a run finds the link; the pipelines that own the link by then keep it
- a backfill, an adoption and a selector's change window take live and suspect posts, each with its `status`: a suspect post
  missed one check and may still be on offer. Gone, merged and purged posts are left out, and a write to a gone post
  reaches no subscription that never saw it. A post that comes back from suspect or gone, by a check, a capture, a merge
  or an unmerge, reaches a matching subscription that never saw it as `post.new`. The post's own status before and after
  the write decides that, never one link's: a check that finds a link gone, or there again, while another link keeps the
  post live tells such a subscriber nothing, and neither does an undone merge about a survivor that stayed. The merged
  post an undone merge gives back counts as gone before it
- a lifecycle write that also changed the post's content or links (a check whose gone link had supplied the text, an undone
  merge) is judged once more as a content change, right after its own event and at the same revision. Only a new verdict is
  sent: `post.unmatched` to a holder it no longer matches, `post.changed` to one it matches again, and the post to a
  subscription that never saw it and did not match it before the write
- a post's status comes from its links with checks while it has any. When they are all gone, the post stays gone although a
  source without checks lists it, and it reaches no new subscriber until one of them returns
- HTTP capture/observation/merge controls require operator scope; no tenant can ingest into or merge the shared pool
- `SaveCaptureAsync`: only changed content creates a capture, so a hash-identical one creates no new capture or delivery
  revision; matching content still refreshes link evidence, scheduling and state, and a stale observation returns the
  existing post; replayed negative observations count once per run
- evidence about a link is ordered by when its page was read, never by when it was stored: a capture carries
  `capturedAtUtc`, an observation `observedAtUtc` (UTC, optional; left out it means "read when stored"). An observation read
  no later than the link's newest evidence is logged and moves no state, so a page read before an absence never revives a
  link; `lastCheckedAtUtc` and `lastSeenAtUtc` hold read times
- an observation, and a capture that arrives over HTTP, may be dated at most 5 minutes ahead of the store's clock, so a
  caller's clock that runs a little ahead keeps working. A later time is refused as `Validation` with a message that names
  the field, never the value: it would outrank every true read until that time came
- 404/410 evidence counts only for a link whose source declares a check schedule (check capability `full`); challenges and rate limits never establish disappearance
- post links expose the last recorded availability observation and last confirmed-present time separately from
  their immutable content-capture time; outcome, HTTP status, run ID/kind and observation count explain the evidence
- next-check eligibility does not promise execution; the console separately reports enabled check schedules
- re-extracting a historical capture does not advance its last-seen time to the ingestion time
- merges retain an undo record; undo restores moved links and prevents the separated posts from being auto-merged again
- a post whose title or text has no done `post-tags` answer is queued in the write's transaction when tagging is on and
  its title and text come from sources that allow AI; a done answer that changes `base` raises the revision and appends
  `post.changed`, and that tag-only revision keeps its content hash, so it queues nothing
- a done `post-tags` answer about the post's current title and text queues Layer 2 extraction in the same transaction
  when `IPostExtractionDemand` wants its (subject type, domain) pair; the answer is stored per post, content and use case
  in `scfd.post_extractions` with verbatim evidence for every date, price and rental term, and a done one is replaced only
  by a done answer that read the same revision or a later one. A done `extract-event` answer
  about that content gives the post its `formatType`, an estimated date where none is stated and, when unset, the type
  `event` (`packages/Module/PostExtraction/post-extraction.md`), a new revision when the post changes; a done
  `extract-listing` answer reaches the subscriptions that hold the post as `post.extracted` (§ Listing delivery);
  `development/extraction.md`
- a post whose title and text come only from source sections that declare the tags they imply (OLX's rental catalogs, Joymee's and BirBir's apartment rentals)
  is tagged in code with the write, tier `Rules`, and queues no `post-tags` call: `development/post-tags.md`
- a done extraction answer queues the post's subject resolution in the same transaction when `Scfd:Subjects:Enabled`
  is set; resolution binds the post with a role (`announcement`, `update`, `report`, `mention`, `unsure`) to one event or
  listing in `scfd.subject_relations`, keeps edition history in `scfd.subject_occurrences`, flags a weak or ambiguous
  match instead of binding it, and never writes the post or a delivery event; § Subjects reads them;
  `development/subjects.md`
- delivery stores immutable revision snapshots; `wod.event.v1` selects the event projection while retaining post identity and provenance
- a selector subscription follows tags and sources instead of one pipeline: § Subscription selectors
- a post the subscription holds whose newest revision fails its filter or section arrives once as `post.unmatched`
  (that revision's identity, number and payload); later failing revisions, a restore from gone included, are withheld,
  lifecycle events (`link.state`, `post.merged`, `post.unmerged`, `post.purged`) still arrive, and the next passing
  revision arrives as `post.changed`. An absent or throwing filter decides nothing and sends no `post.unmatched`
- pull cursors contain the subscription and `(transaction, row id)` position, and read only below PostgreSQL's snapshot horizon
- a transaction committed late therefore cannot be skipped by an identity-only cursor; an old cursor replays stable event IDs
- delivery is at least once with no global order: a consumer applies the highest `Revision` per post and dedupes on
  `EventId` within one subscription
- `DeliveryEvent.EventId` is unique across logs and stable across redeliveries and cursor replays; `ItemId` is the content
  identity across subscriptions, never the dedupe key
- a pull client holds the cursor and commits it only after it stores the page; the log keeps every event while its
  subscription exists, so an older cursor of the same subscription replays from there and none starts over; a malformed
  cursor, or one of another subscription, is rejected
- module and HTTP forms share `RunBrokerConformance` and `PostDeliveryBrokerConformance` with the consumer fakes

`AddScfdClient` registers the registry and `IContentSourceDirectoryBroker`: `GetAvailableContentSourcesAsync` lists the
sources that are on, with their publishers. A post is read through `IPostBroker`, which `AddScfdDataClient` registers.
`Client.Runs.AddScfdRunClient`, `Client.Delivery.AddScfdDataClient` and
`Client.Sources.AddScfdContentSourceClient` add operational HTTP brokers under the same endpoint and credential.
The module's `Module.*` registration extensions likewise opt each capability in separately.

`AddScfdRealEstateClient` registers `IRealEstateSearchBroker` against the separate
[real-estate search host](../codebase/scfd.backend-services/packages/Module/Search/search.md). Each category
route requires `posts:read` and scopes search pages to that category and the caller's tenant.
The interface is the Client package's own: only HTTP serves it, so the module has no in-process form.

---

### Run feed

- Channel: Postgres `scfd_run_changed`, notified by the `AFTER INSERT OR UPDATE` row trigger of `scfd.runs`
  (migration `010-runs`) with
  `{ runId, pipelineId, contentSourceId, status }`; delivery waits for the commit. The module reads it through
  `IRunChangeFeed`, which is Module-public and not part of this contract yet.
- Hub: SignalR `/hubs/scfd` on `Scfd.Api`, authenticated like `/api` (the console session cookie, or the API key in the `X-Api-Key`
  header, which a service client sets on the WebSocket; a key is never read from the URL query) and authorized by `pipelines:read`.
  A client calls nothing. The session cookie is `SameSite=Lax`, so a browser puts it on no socket another site's page opens.
- Messages: `RunChanged({ runId, pipelineId, contentSourceId, status })` and `RunsResync()`. A run's first change in a 500 ms window is sent
  at once; its later changes in that window coalesce to the latest, sent when the window closes. Each is a hint to read the run over REST
  (`GET api/runs/{id}`, `GET api/content-sources/{id}/runs`); the counters are not in it.
- Visibility: every connection receives every run, as any caller with `pipelines:read` may read any existing pipeline's runs over REST.
- Resync: the listener's connection drops and returns, a subscriber's buffer overflows and drops a change, or the broadcaster restarts,
  and changes are lost; the hub sends `RunsResync()` ahead of the window's changes, and a client reads its runs again, as it does after
  each connect.

## Subscription selectors

A selector subscription (`SubscriptionType.Selector`) follows Layer 1 tags and sources over the pool instead of one
pipeline, so a client configures what it needs as data: subject types, taxonomy domains, topics, timeframes and sources.
It keeps one event log and one cursor, and it keeps no pipeline alive. `SubscriptionSelector`, `SelectorRules` and the
pure `SubscriptionSelectorMatcher` live in `Abstractions/Delivery`; the module, the fake, the preview and the diff all
call that one matcher, so a selector means the same everywhere.

- One fixed boolean form: `subjectTypes ∧ (domains ∨ topics) ∧ ¬excludeDomains ∧ ¬excludeTopics ∧ ¬excludeTimeframes ∧
  contentSources`; each domain include carries an `except` list. It expresses AND, OR and NOT without a free expression tree.
- A selector subscription needs a `name` (`^[a-z0-9][a-z0-9-]{0,63}$`, unique per tenant among non-archived
  subscriptions); it refuses `filterKey` and `pipelineId`. Events binds an intake source to it as `selector:{name}`.
- Matching reads the delivered revision's own envelope: `Base.Tags` of tier `SmallModel` or `Rules` (`type:`, `domain:`,
  `topic:`, `timeframe:`), never `scfd.post_tags`, so the verdict judges exactly what the event carries. A `Rules` tag is
  a source section's implied tag (`section-implied@1`), so an OLX rental ad is judged by `subjectTypes: [listing]` at once.
- A selector subscription's first event for a post is `post.new`, whatever content write came first; a lifecycle event
  of a post it has never seen is withheld, unless it brings the post back live (§ Deliverability).
- `archived` is terminal; `active` and `suspended` swap. Channel subscriptions are untouched: no data migration.

### The selector's wire

camelCase, enums as labels, nulls omitted (§ Wire):

```jsonc
{
  "subjectTypes": ["event"],                         // ⊆ {event, listing}; empty = no type clause
  "domains": [                                       // OR with topics
    { "key": "style-fashion", "except": ["style-fashion/beauty"] },
    { "key": "business-and-finance/industries/apparel-industry" }
  ],
  "topics": ["textile", "ikat"],                     // whole-token terms
  "excludeDomains": [],                              // veto
  "excludeTopics": [],                               // veto
  "excludeTimeframes": [],                           // veto on the `timeframe:` tag (upcoming|ongoing|past|evergreen|unsure); absent tag → no effect
  "contentSources": {
    "include": [ { "contentPublisherId": "…", "context": { "defaultKind": "trade-fair" } } ],  // exactly one of contentPublisherId | contentSourceId | pipelineId
    "exclude": [ { "contentSourceId": "…" } ]                                             // no context on exclude refs
  }
}
```

- A request: `SubscriptionDeclaration` with `selector` and `name` (`pipelineId` is optional: a channel needs it, a
  selector refuses it); a change: `SelectorUpdate { selector, windowSinceUtc?, updatedBy? }`.
- A subscription reads back `name`, `selector` and `selectorVersion` (from 1, raised by each change).

### Limits

`SelectorRules` holds them; `SubscriptionSelectorValidator` (`Scfd.Validation`) applies them in every form.

- `domains` ≤ 50; `except` ≤ 20 per domain, each strictly under its key; `topics` and `excludeTopics` ≤ 100 each;
  `excludeDomains` ≤ 50; `excludeTimeframes` ≤ 5; refs ≤ 200 per list; a ref's `context` ≤ 32 pairs (key 1-64 chars,
  value ≤ 512).
- Keys match `^[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*$`; topics match `^[a-z0-9]+(-[a-z0-9]+)*$`, at most 40
  characters (the Layer 1 slug form); timeframes are `upcoming`, `ongoing`, `past`, `evergreen` or `unsure`.
- `Normalize` trims, lowercases, drops duplicates and keeps order; a domain listed twice keeps its first place, and a
  source ref that repeats an earlier ref's ids and context is dropped. Source ref contexts keep their keys and values as
  given.
- The module also refuses a domain key absent from the active taxonomy, and a source ref that names no source, publisher
  or pipeline that is stored.
- A change window defaults to 30 days, reaches back at most 365 days and takes in at most 10,000 posts the subscription
  does not hold. The posts it holds are always judged, however many there are.

### Evaluation

`SubscriptionSelectorMatcher.Evaluate(selector, post facts, sections, schema, subscription context)` is pure and returns
a verdict (`match`, `noMatch`, `pending`), the clauses that decided it and the merged context. The first step that
decides ends it:

```text
input: selector, post facts (envelope, links [linkId, contentSourceId, contentPublisherId, url], primaryLinkId),
       sections (pipelineId → the linkIds that pipeline found), schema, subscription context
1  schema == "wod.event.v1" and envelope.Type != Event          → noMatch [no-schema]
2  ref matches link: publisher = link.contentPublisherId | source = link.contentSourceId
                     | section: section.linkIds holds link.linkId
   eligible = links where (include empty or some include ref matches) and no exclude ref matches
   eligible empty                                                → noMatch [no-content-source]
3  context link = primaryLinkId if eligible, else first eligible link (post.Links order)
   context = subscription context, then contexts of include refs matching the context link,
             publisher refs, then source refs, then section refs, each in list order; later keys win
4  no tag clause (subjectTypes, domains, topics, excludeDomains, excludeTopics, excludeTimeframes all empty) → match [contentSources]
5  small = envelope.Tags where TierLevel ∈ {SmallModel, Rules}; small empty → pending [untagged]
6  type = value of the "type:" tag or null
   subjectTypes set: type null → pending [unsure-type]; type ∉ subjectTypes → noMatch [no-type:{type}]
7  nodes = MostSpecific(values of "domain:" tags); topics = values of "topic:" tags
8  any node AtOrUnder an excludeDomains key e                   → noMatch [exclude-domain:{e}]
   any topic TokenMatch an excludeTopics term t                 → noMatch [exclude-topic:{t}]
   the "timeframe:" tag value ∈ excludeTimeframes                → noMatch [exclude-timeframe:{t}]  (no tag → no effect)
9  domains and topics both empty                                 → match [type:{type}] (or [] without subjectTypes)
10 for each domain d: under = nodes AtOrUnder d.key
     some n in under is under none of d.except                   → hit domain:{d.key}
     else each except e covering a node in under                 → blocked except:{e}
   for each topic term t: some topic TokenMatch t                → hit topic:{t}
11 hits                                                          → match [type:{type}?] + hits
   else                                                          → noMatch (blocked, or [no-subject])
AtOrUnder(n, k): n == k or n starts with k + "/"
TokenMatch(topic, term): term's '-' tokens occur as a contiguous run of topic's '-' tokens
MostSpecific(set): drop n when another m in set has m starting with n + "/"
```

- A section ref names a pipeline and takes the links that pipeline found, imported ones included; its scope and path do not
  count. Two refs of pipelines that both found the context link both add their context, and the later ref wins.
- Domain checks use the most specific tagged nodes: `PostTagsOverlay` adds every ancestor, so `domain:style-fashion`
  sits on each beauty post and `except` must see the leaf.
- Topic terms match whole hyphen tokens: `clothing` matches `designer-clothing`; `textile` does not match `textiles`.
  Plurals stay explicit.
- A post with no `SmallModel` or `Rules` tag, or no `type:` tag while `subjectTypes` is set, is **pending**: no event, no
  `post.unmatched`. The tags' own `post.changed` re-judges it.
- A `wod.event.v1` selector needs `Base.Type == Event`, else `noMatch` (`no-schema`).
- `excludeTimeframes` reads a `timeframe:` tag on the envelope; a post without one is never vetoed and never pending.
  The Layer 1 overlay writes the tag when a model's tags answer names a timeframe; a rule's answer writes none.
- Clauses: `type:{type}` · `domain:{key}` · `topic:{term}` · `contentSources` for a match; `except:{key}` ·
  `exclude-domain:{key}` · `exclude-topic:{term}` · `exclude-timeframe:{value}` · `no-type:{type}` · `no-content-source` ·
  `no-schema` · `no-subject` for a `noMatch`; `untagged` · `unsure-type` for a `pending`.

### Deliverability

`SubscriptionSelectorMatcher.Choose(type, verdict, seen, unmatched, stateChanged, status, returning)` names the one event a
write appends to a selector subscription's log, or none. Content writes are `post.new`, `post.changed` and `post.extracted`; every
other type is a lifecycle write (`link.state`, `post.merged`, `post.unmerged`, `post.purged`, `post.relisted`).

| Seen by the subscription | Verdict | Write type | Appends |
|---|---|---|---|
| no | match | `post.new` · `post.changed` · `post.extracted`, the post live or suspect | `post.new` |
| no | match | lifecycle, the post suspect or gone before it and live after it | `post.new` |
| no | match | any other lifecycle write | nothing |
| no | match | any, the post gone or merged after it | nothing |
| no | noMatch · pending | any | nothing |
| yes | match | any | the write's own type |
| yes | any | lifecycle | the write's own type |
| yes, newest content record `post.unmatched` | noMatch · pending | content | nothing |
| yes | noMatch | content | `post.unmatched` (once) |
| yes | pending | content | the write's type only when the post's state changed, else nothing |

"Seen" and "newest content record" are read as `DeliveryEventWriter.AppendAsync` reads them (the lateral `previous` and
`revision` subqueries over the subscription's log, in `PostgresSubscriptionRepository.ReadChannelsAsync`). A pipeline
subscription follows the same first four rows, its section and filter in the verdict's place
(`ChannelDeliveryRules.Choose`). One thing differs: a `post.changed` of a post it never saw stays `post.changed`, unless
its pipeline finds the post with that write or the write brings the post back.

Two writes are judged as content although their own type is none, and append only a verdict the log does not hold yet:

- a lifecycle write that changed the content or the links, after its own event and at the same revision;
- a pipeline's first find of an unchanged post, for the selectors that name the pipeline; one that names it only under
  `exclude` gets no `post.new` from it. It raises no revision, so its
  `post.unmatched` or `post.changed` has an item id of its own (§ Event additions). A changed context alone sends nothing:
  a held post takes it with its next content event.

A `post.extracted` never stands in for another event. When the table names `post.new` or `post.unmatched`, or the log
still ends in `post.unmatched` while the post matches, that event (`post.changed` in the last case) goes first and without
the answer; the answer follows as `post.extracted` unless the post is unmatched.

### Event additions

- `DeliveryEvent.match` (`SubscriptionMatch`): `{ selectorVersion, verdictType: match | noMatch | pending, clauses[] }`;
  omitted for channel subscriptions. It rides each event and is stored in `scfd.subscription_event.matched`
  (`{ selectorVersion, verdictType, clauses, context }`); it is never written to the shared post, and the `wod.event.v1`
  payload bytes stay as they were.
- Payload: for a selector event, after the schema's render, the top-level `context` is the stored `matched.context`, for
  any schema: each include ref's opaque `context` is the "defaults in the payload" (a channel's `defaultKind`), and it
  survives Events' backlog pass, which re-maps from the stored payload. Channel events render byte-identically.
- `DeliveryEvent.context` stays the subscription's own context.
- Item id: ingest and subscribe-backfill keep `sha256("{postId:N}:{revision}:{type}")`; a selector change and `adopt` use
  `sha256("{postId:N}:{revision}:{type}:s{selectorVersion}")`, so a second unmatch or re-match at the same revision is
  not swallowed by the item's unique index; a verdict that a pipeline's find turned uses
  `sha256("{postId:N}:{revision}:{type}:f{linkId:N}:{pipelineId:N}")`, the first new pipeline by id when the find has more;
  a listing answer's `post.extracted` uses
  `sha256("{postId:N}:{revision}:{type}:ai{promptVersion}:{model}")`, longer for an answer that read an earlier revision
  (§ Listing delivery), and the plain event other than `post.new` that goes before it adds `:t{ticks}`, the write's time.
- Reasons: `ingest` (writes), `backfill` (new matches from subscribe, a change or an adopt), `resync` (an unmatch or
  re-match from a change or an adopt).

### Subscribing, changing and stopping

- Every subscribe and preview takes the schema `wod.post.v1`, `wod.event.v1` or none, which reads as `wod.post.v1`
  and is spelled exactly so; any other is a `Validation` failure. A subscription stored with another
  schema keeps reading as `wod.post.v1`.
- `SubscribeAsync` with a `selector`: `name` required and free (`Conflict` when a non-archived subscription of the tenant
  holds it); `pipelineId` and `filterKey` refused; the selector is
  normalized and validated (limits, taxonomy keys, refs that exist). One selector subscription follows the pool: sources are refs to a publisher, a source or a section (what a pipeline found), judged per link; an empty include
  means the whole pool, exclude wins. Backfill `Live` or `Since` appends `post.new` (reason `backfill`) for each live or
  suspect match.
- Every subscribe with a backfill, a channel's too, reads, judges and renders the pool before it takes the pool lock. Under
  the lock it judges only the posts that changed or were found meanwhile and copies the prepared events into the log, so a
  capture waits for that copy alone.
- `SetSelectorAsync`: only on a selector subscription, not archived. A selector equal to the stored one returns
  `IsUpdated = false` and writes nothing. Otherwise the version rises, and one window re-judges on the same cursor: every
  post the subscription has any event of, plus live and suspect posts it does not hold changed since `windowSinceUtc`
  (default 30 days, at most 365; more than 10,000 such posts are refused and nothing is written). A post held and no longer
  matching arrives as `post.unmatched` (reason `resync`), an unmatched post that matches again as `post.changed`
  (`resync`), a post not held that now matches as `post.new` (`backfill`); a pending post is counted. Item ids carry
  `:s{version}`. Each version and its counts are kept in `scfd.subscription_selectors`, with `updatedBy`.
- The window is judged before the pool lock is taken, and under the lock only the posts that changed or were found
  meanwhile are judged again, so captures wait for the write alone. Two changes at once run one after the other.
- `SetStateAsync`: `active` ↔ `suspended`; any state → `archived`; `archived` → another state is a `Conflict`; the same
  state returns the subscription unchanged.
- A subscribe, a selector change and a state change queue no AI pass: operators alone switch tagging and extraction on.

### Preview

`ISubscriptionPreviewBroker.PreviewAsync(request)` judges a selector, saved or not, over the pool's live and suspect posts that
changed since `sinceUtc` (default 30 days, at most 365; at most 5,000 posts, `isTruncated` past it) and writes nothing.
Access is as for subscribing: an active tenant, else `NotFound`.

- Counts by verdict (`matched`, `noMatch`, `pending`), `tagged` (posts with any `SmallModel` or `Rules` tag) and a row per source of
  each post's context link.
- `unextracted`: the matched events and listings that arrive without extracted fields because no operator asked for them: their
  content has no done extraction, and no wanted pair names their topic or a source of their text is not `auto`.
- Per clause: for each subject term (`domain:{key}`, `topic:{term}`) `adds` counts matched posts that no other subject
  term admits; for each exclusion (`except:{key}`, `exclude-domain:{key}`, `exclude-topic:{term}`,
  `exclude-timeframe:{value}`, `type`) `removes` counts posts that match once it alone is removed (for `type`:
  `subjectTypes` cleared).
- `samples` (0-50): the newest matches, titles from `base.title` and `base.extras.postTags.titleEn`. `nearMisses`: up to
  10 newest `noMatch` posts that one relaxation of the selector admits, `clauses` naming that relaxation.

### Extraction and operations

- Extraction: `Scfd:Processing:Extraction:Wanted`, the operators' list of (subject type, domain) pairs, alone says what is
  extracted (`IPostExtractionDemand`), for every post of the pool. A subscription switches nothing on: one whose topics are not on the
  list is valid and delivers its posts without extracted fields, which the preview and the diff count as `unextracted`.
- `ISubscriptionOperationsBroker` (module; the `subscriptions` host verb calls it):
  - `DiffAsync`: current verdicts of a selector subscription against a registered filter over a window (default 7 days,
    at most 365, at most 10,000 posts); counts for both, each side only, pending and `unextracted`, and the disagreeing posts with
    their clauses, subject type, domains, topics and timeframe. Stateless; writes nothing.
  - `ExplainAsync`: one post's current-revision verdict, clauses and merged context, and whether the subscription holds
    it (`none`, `held`, `unmatched`).
  - `AdoptAsync`: for a selector subscription of the same tenant, writes `post.unmatched` (`resync`) for
    live and suspect posts that other subscriptions delivered and the selector rejects, and `post.new` (`backfill`) for
    matches it never held; a pending post is counted. Item ids carry `:s{version}`; `isDryRun` writes nothing and a second
    run writes nothing. A selector that changes while the adoption judges is a `Conflict`: run it again.

### The `subscriptions` host verb

`dotnet Scfd.Api.dll subscriptions …` on the source host: the report on stderr, the last stdout line one JSON
object; exit 0 done, 1 refused or not found, 2 usage. `--subscription` takes an id or a name (a name needs
`--tenant <slug>` when two tenants hold it).

```text
subscriptions list [--tenant <slug>]
subscriptions show --subscription <id|name> [--tenant <slug>]
subscriptions selector --subscription <id|name> [--tenant <slug>] [--set '<selector json>'] [--since <yyyy-mm-dd>] [--by <who>]
subscriptions state --subscription <id|name> [--tenant <slug>] --state active|suspended|archived
subscriptions preview --subscription <id|name> [--tenant <slug>] [--since <date>] [--samples N]
subscriptions diff --subscription <id|name> [--tenant <slug>] --against <filter key> [--since <date>] [--limit N] [--counts-only] [--pending]
subscriptions explain --subscription <id|name> [--tenant <slug>] --post <id>
subscriptions adopt --into <id|name> --from <id>[,<id>…] [--tenant <slug>] [--dry-run]
```

- `selector` without `--set` prints the stored selector; with it, `SetSelectorAsync` (`--by` defaults to `operator`).

---

## Subjects

`ISubjectsBroker` (`Subjects`) — the subjects posts are about and their change feed, read-only, over the pool
(build plan step D, scfd-entity-model #2 and #8). Resolution, merge and split are the module's `ISubjectBroker` and the
`subjects` host verb.

| Member | Returns | Failures |
|---|---|---|
| `SearchAsync(query?, year?, subjectType?, domain?, limit = 20, cursor?)` | `CursorPage<SubjectSummaryModel>` newest first; with a query the best matches alone, on one page without a `next`: type, name, aliases, primary domain, status, cadence, `score`, `years` (each `SubjectYearSummaryModel`: real occurrences, posts, `isPredicted`), the predicted next start, counts of occurrences, posts and sources, `goneAtUtc`. A `year` keeps the subjects with an occurrence (predicted too) or a post in it, before the limit cuts | `Validation` query over 300, year outside 1900–2200, type, domain key, limit outside 1–100, a malformed cursor or one of another read, a cursor with a query |
| `GetAsync(subjectId)` | `SubjectTimelineModel`: the subject, `requestedId` when merged, posts and sources, `years` each with its `OccurrenceModel`s (label, starts, ends, precisionLevel, certaintyType, `isPredicted`, status, `place`) and posts, `goneAtUtc` | `NotFound` subject |
| `GetAllPostsAsync(subjectId, year?, role?, limit = 50, cursor?)` | `CursorPage<SubjectPostModel>` newest posted first: post id, role, updates, occurrence, `year`, title, link, source id and name, posted at, first seen, bound at | as `GetAsync` · `Validation` year outside 1900–2200, role, limit outside 1–200, a cursor of another subject |
| `CalendarAsync(from, to, domain?, subjectType?)` | `SubjectCalendarEntryModel` earliest first: the event (id, type, name, domain, cadence), its `OccurrenceModel` and posts | `Validation` `to` before `from`, `to` over 366 days after `from`, type, domain |
| `PullEventsAsync(cursor?, limit = 100, subjectType?, domain?)` | `CursorPage<SubjectEvent>`: event id, `SubjectEventType` type, when, the subject's id, type, name, domain, status and cadence, the occurrence after and `previous` before, `updates`, `relatedSubjectId`, `replacesOccurrenceId`, the post that caused it | `Validation` limit outside 1–500 or a malformed cursor |

- An occurrence is in every year it has a day in, so one from 28 December to 5 January counts in both years. The search's
  `year`, the `years` of a subject and its timeline, and the `year` of `GetAllPostsAsync` all follow it, and a post goes with
  its occurrence.
- `goneAtUtc` on a subject says every post it counts is `gone` at its source: the time the last of them was found gone.
  It is null while one is live or suspect, and on a subject with no post. It is computed at read: no column, no feed event.
- A post's `year` is its occurrence's start year, else its posted year, else its first-seen year; only surviving posts
  count. Every form runs the same request validators; `SubjectQueryRules` holds their bounds, `SubjectErrors` the errors.
- The change feed is `scfd.subject_events`, appended in the changing transaction: `subject.created`, `subject.updated`,
  `subject.merged`, `subject.split`, `occurrence.added`, `occurrence.updated`, `occurrence.confirmed`,
  `occurrence.predicted`, `occurrence.removed`. Its cursor follows the pull rules: `(transaction, row id)` below the
  snapshot horizon, opaque; an older cursor replays, an empty page returns the cursor given.
- Subscription delivery does not read the feed; per-subscription routing of subject events is a later selector field.
- Routes: `GET api/subjects?q&year&type&domain&limit&cursor`, `GET api/subjects/{id}`,
  `GET api/subjects/{id}/posts?year&role&limit&cursor`, `GET api/subjects/calendar?from&to&domain&type`,
  `GET api/subjects/events?cursor&limit&type&domain` (`SubjectRouteConstants`); `{ data }` envelope.

| Form | Implementation | Registration |
|---|---|---|
| 1 | `ModuleSubjectsBroker` (Module, `Subjects/`) | `AddScfdSubjectReads()`, which `AddScfdSubjects()` and Hosting call |
| 2/3 | `ApiSubjectsBroker` (Client) | `AddScfdSubjectClient()` after `AddScfdClient`; the caller needs `posts:read` |
| fake | `FakeSubjectsBroker` (Testing) over the registry and post fakes; `Seed` stands in for resolution, `Append` adds a change | constructed |
| fe | `createSubjectsClient` (`fe-scfd/kit`, also `createScfdClient().subjects`) over the same routes; the models in `fe-scfd/contracts` (`SubjectModels.ts`) | the console's Subjects page |

- Conformance: `SubjectsBrokerConformance` runs against all three; it seeds through `SeedAsync` (the module's writers
  for the module and client, `Seed` for the fake), so the client form always targets the in-process host.

---

## Sources overview

`IContentSourceOverviewBroker` (`Sources`) — the console's Sources area, read-only over the registry, run, post and delivery
stores. Publishers and display names are `IRegistrationBroker`'s; the reading pace is `IRunBroker`'s.

| Member | Returns | Failures |
|---|---|---|
| `GetAllOverviewsAsync()` | one `ContentSourceOverviewModel` per registered source that is turned on, by name: operational `status`, persisted `contentSourceStatus`, `lastPostFollowUpCapture` with its work `type` and `lastSuccessfulPostFollowUpCapture` (both details runs only, below), `nextPostFollowUpCaptureAt`, `postCount`, `processedCount` (the source's non-merged posts with a done tags answer, equal to the unfiltered processed `total`), `newPostsDaily` (14 UTC days, today last), `sections` (one per pipeline, whose `posts` are those it found before any other pipeline of the source), `health` | |
| `GetSummaryAsync(contentSourceId)` | `ContentSourceSummaryModel`, the Overview tab's one read: `sections` (those with an available stage, in the overview's order, each with its `stages`), `attention` (below) and `days` (below) | `NotFound` source |
| `GetAllContentSourcePostsAsync(contentSourceId, limit = 200)` | `ContentSourcePostModel` newest first: title, type, status, revision, first seen, last changed, the section that first captured it, stated start, URL, its images (`imageUrl` is the first; a copied one is SCFD's asset route, else the source URL; never a `fileRef`) | `NotFound` source · `Validation` limit outside 1–500 |
| `QueryContentSourcePostsAsync(contentSourceId, query)` | `ContentSourcePostPage(items, nextCursor, matched, total, ignored, facets)` under the general filter set (below); each item carries `goneAt` | `NotFound` source · `Validation` limits, an unknown sort or a cursor of another query |
| `QueryContentSourceProcessedAsync(contentSourceId, query)` | `ContentSourceProcessedPage(items, nextCursor, matched, total, ignored, facets)` under the general filter set (below), `type` naming the tags' subject type: every surviving post with a done `post-tags` answer — the post's card fields (`type`, `status`, `postedAt`, `language`, `pipelineId`, `imageUrl`, `goneAt`, read as the Posts list reads them), its `ProcessedTagsModel` (subject type, domains with labels, topics, about, timeframe, English title, flags), the extraction of its tagged type about the same content with an event or listing summary — each answer's `ProcessedAnswerModel` (provider, model, prompt version; cost, latency and input and output tokens from the inference log); the tags and the extraction each with `isParked` and `failureCount` from the post's queued row of that pass, `true` once it is parked (§ AI operator controls) | `NotFound` source · `Validation` limits, an unknown sort or a cursor of another query |
| `GetContentSourceProcessedPostAsync(contentSourceId, postId)` | `ContentSourceProcessedPostDetailsModel` for one post the processed list shows: `post` (the list's `ContentSourceProcessedPostModel`, with every tag and the unsure flags), `evidence` (the quotes the stored extraction answer keeps: for an event `name`, `place`, `formatType`, `accessType`, `status`, `occurrences[i]` with its `certaintyType`, `prices[i]`, `registration.opens`/`.deadline` with their value and `languages`; for a listing `price`, `space.level` and `rentalTerms.{term}` with value and status; none without a done extraction), `passes` (the `post-tags` pass, then the extraction's: `passType`, `status`, `errorType`, `isParked`, `failureCount`, `inferenceId`, and the `ProcessedAnswerModel`) | `NotFound` source · `NotFound` post another source holds, one not tagged yet, or an unknown one (`ContentSourceProcessedQueryRules.PostNotFound`) |
| `GetAllPostRevisionsAsync(postId)` | `PostRevisionModel` newest first: `revision`, `at`, `updatedFields`; empty for a post stored before revisions were kept | `NotFound` post |

- `isAvailable` is false for a source whose package this host has not loaded (`EligibleContentSources`). The rules
  below then yield to `ContentSourceAvailabilityRules`: `status` is `idle`, there is no `nextPostFollowUpCaptureAt`, and
  each section has `isCollecting: false` and no `nextDueAt`, `nextWorkType` or `postFollowUpCaptureType`; stored facts
  stay. The summary still lists the stages the settings and the adapter allow, which `GET api/pipelines/{id}/stages`
  reports as `isAvailable: false`; each has no `nextDueAt` and is never `isOverdue`.
- For an active source, operational `status` is `needsAttention` while the host is paused,
  even with a run queued behind the pause; else `collecting` while a run is queued, running or paused; else `needsAttention`
  when the host has failed 3 or more times in a row, the last collection or processing run failed, or a section stage
  needs attention as the summary judges it (`ContentSourceSummaryRules.IsAttentionNeeded`): the stage's `lastRun` failed — the
  `stageFailed` item; a cancelled or interrupted run and an `isOverdue` stage do not count; else `healthy` when a
  section has automatic work; else `idle`. The module reads every listed
  source's stage runs in one query, the summary's own. A source that is not `active`, or is turned off, needs attention.
  `contentSourceStatus` distinguishes these causes without
  inferring enablement from operational health.
- A section's `isCollecting` requires a readable source, an active pipeline and an enabled, non-manual Capture,
  Post Preview Capture, Post FollowUp Capture or Post Content Processing schedule whose stage is not disabled. `nextDueAt` and `nextWorkType` identify the
  earliest such due schedule.
- A section's `name` is its pipeline's stored name. `label` and `locale` are what the source's reader declares for the
  section at that address, the `label` in the caller's language; both are absent where the reader declares none.
- `lastPostFollowUpCapture` is the source's newest details run, a `capture` or a `postFollowUpCapture`
  (`ContentSourceCollectionSelection.DetailsTypes`), whatever its outcome, and `lastPostFollowUpCapture.type` says which;
  `lastSuccessfulPostFollowUpCapture` is the newest of them that completed or ended partial, even with 0 new posts. Only a
  details run covers the source's posts: a `postPreviewCapture` run pages through the listing without the details and a
  `postContentProcessing` run works on stored posts, so neither moves the two fields, while `status` still weighs them.
- `sections[].postFollowUpCaptureType` selects the available manual action: enabled legacy Capture, then a configured,
  non-disabled Post FollowUp Capture, Post Preview Capture or Post Content Processing stage. Stage automation may be off while manual execution remains
  available. An unreadable source or inactive pipeline has no manual kind. Nullable type fields are omitted on the
  wire.
- The post resolve writes `scfd.post_revisions` on create (`updated_fields = {created}`, `PostRevisionConstants.Created`)
  and on each revision rise, naming the top-level `base` fields that changed (never `extraction`, `fieldSources`,
  `flags`); `PostRevisionModel.UpdatedFields` is empty when only the post's state or provenance moved.
- The processed read picks the tags answer a post's own resolve picks (the done answer about its current title and text,
  else the newest done one) and the extraction about that answer's content; cost and latency
  are the answer's attempt as the AI module's inference log holds it, read by the post revision it answered, and absent
  when the log holds no row for it: every internal host composes the log's read side whatever
  `Scfd:Processing:Ai:Enabled` says, and only a public host keeps none; the fake keeps no log. It carries no post text
  beyond the title, and its summaries leave out the evidence quotes. The details read returns them (`evidence`), for the
  fields its row above names and no other; `inferenceId` is the stored `inference_id` of each answer, present with or
  without the inference log, absent in the fake.
- Summary (`GetSummaryAsync`, `ContentSourceSummaryRules`, shared by every form):
  - A stage is available as `GET api/pipelines/{id}/stages` reports it (readable source, active pipeline, adapter
    steps, a discovery catalog for Post Preview Capture), less a stage turned off (`stage.isDisabled`). Stages keep the console order
    Post Preview Capture, Post FollowUp Capture, Post Content Processing; a run belongs to the stage of its own work kind (`PipelineStageKinds.StageOf`), so
    capture, check and refresh runs belong to none.
  - A stage's `modeType` is `scheduled` when an enabled, non-manual, non-disabled row of its kind drives it, else
    `onDemand`. `every` is that row's interval (none on a cron) and `nextDueAt` its due time. `isOverdue` holds when
    `nextDueAt` lies more than one `every` in the past.
  - `lastRun` is the stage's newest finished run (completed, partial, failed, cancelled, interrupted); `activeRun` is
    its queued, running or paused run. `pending` and `failed` (Post FollowUp Capture only) are the stage list's counts of
    discoveries with `detail_state` `pending` (queued) and `failed` (parked included). A section's `name` is the
    pipeline's name, else its URL, else the source's name.
  - `attention` holds only problems that need action, danger before warning, then newest `at` first (none last);
    ties keep sections first, in stage order, then the host and runs. A cancelled or interrupted run resolves itself
    and a late schedule shows in the console's header, so neither raises an item:
    - `stageFailed`: the stage's `lastRun` failed (danger); `at` is when it finished.
    - `backlog`: a Post FollowUp Capture stage has `pending` + `failed` > 0 and its `lastRun` is not completed or partial
      (warning); `count` is that sum.
    - `consecutiveFailures`: `health.consecutiveFailures` from 1 (warning) and from 3 (danger); `count` is the
      failures.
    - `hostPaused`: `health.pausedUntil` is in the future (warning); `reasonType` is the pause reason, and there is no `at`.
    - `refusal`: `health.lastRefusal` is newer than `lastSuccessfulPostFollowUpCapture.at`, or there is no successful Post FollowUp Capture
      (danger); `reasonType` is the fetch outcome (`challenge`).
    - `runsNeedAttention`: the source's runs of any kind that finished in the last 7 days and match
      `RunAttention.IsMatch` (warning); `count` is those runs, `at` the newest.
  - The worker being off is the console's own fact (`isLocalWorkerEnabled`); the server adds no row for it.
  - `days`: UTC days of the last 371 (53 weeks), oldest first, that have a finished stage run or a new link. `runs`
    counts the stage runs by the day they finished, keyed by stage, a stage with none left out; `failed` counts those
    that failed; `newPosts` counts the source's links first seen that day (`scfd.post_links.first_seen_at`).
  - Module: the registry's source and pipelines, then four queries whatever the section count — each stage's last
    and active run, each section's pending and subscribers, the attention runs with the last successful Post FollowUp Capture, and
    the days. The overview's two health reads follow, and an index on the finish time serves the finished-time ranges.
- Routes: `GET api/content-sources/overview`, `GET api/content-sources/{id}/summary`, `GET api/content-sources/{id}/posts?limit`,
  `POST api/content-sources/{id}/processed/query` (the Posts query's body, `ContentSourceProcessedQuery`),
  `GET api/content-sources/{id}/processed/{postId}`,
  `GET api/posts/{id}/revisions`,
  and the registry's `GET api/content-publishers`.
  The publisher list carries each publisher's `logoFileId`.
  No route or broker member registers a publisher or a source: only the startup sync does, from the host's content packages,
  and every stored source names its publisher.

| Form | Implementation | Registration |
|---|---|---|
| 1 | `ModuleContentSourceOverviewBroker` (Module, `Sources/`) | `AddScfdContentSources()` |
| 2/3 | `ApiContentSourceOverviewBroker` (Client) | `AddScfdContentSourceClient()` after `AddScfdClient` |
| fake | `FakeContentSourceOverviewBroker` (Testing) over the registry, run, post and delivery fakes | constructed |
| fe | `createScfdClient` (`fe-scfd/kit`): `listContentSourceOverview`, `queryContentSourcePosts`, `queryContentSourceProcessed`, `getContentSourceProcessedPost` | the console's Sources pages |

- Conformance: `ContentSourceOverviewBrokerConformance` runs against all three, seeding answers through `SeedAnswersAsync`
  (`ProcessedAnswerSeed`, its `Evidence` written into the answers' own shape for the module and client, kept as given in the fake: SQL rows for the module and client, `SeedAnswers` for the fake); publishers, names and `maxPages` join
  `RegistrationBrokerConformance`, the reading pace `RunBrokerConformance`. The summary cases finish, refuse and
  schedule through store hooks (`FinishRunAsync`, `RefuseRunAsync`, `SetNextDueAsync`, `FailHostAsync`). The fake
  stands in the generic adapters' stages and seeds what it has no store for (`SeedPending`, `SeedHostFailures`).

### Stages, discoveries and Posts queries

Every route checks the key's scope and returns 404 for an item that does not exist. Successful payloads use
the standard `data` envelope.

| Route | Access | Request and response |
|---|---|---|
| `GET /api/pipelines/{id}/stages` | `pipelines:read` | `PipelineStageModel[]` with effective options, the limits its settings accept, schedule, catalog when available, operation keys, recent runs and, for Post Content Processing, the registered processor keys with their console labels (`processorLabels`) |
| `PUT /api/pipelines/{id}/stages` | operator holding `pipelines:manage`, as `PUT /api/pipelines/{id}` | A `ScheduleDeclaration` with stage options for Post Preview Capture, Post FollowUp Capture or Post Content Processing. Returns whether settings were saved |
| `GET /api/pipelines/{id}/discoveries` | `pipelines:read` | Optional `status` (`pending`, `captured`, `failed`, `gone`), `cursor` and `limit` (default 50, maximum 200). Returns `{data, next, hasMore}` of `PipelineDiscoveryModel`, the newest found first. The opaque cursor is the last row's first sighting by this section and its id, so a run that sees rows again or finds more neither repeats nor skips one: pass `next` back while `hasMore`. A malformed cursor, or one of another section, answers 400 |
| `GET /api/content-sources/{id}/runs` | `pipelines:read` | Optional `pipelineId`, `isAttentionNeeded`, `pageToken` and `pageSize` (default 30, maximum 100). `ContentSourceRunPage` returns runs newest queued first, `nextPageToken`, `totalCount` and the source's whole-history `counts` |
| `GET /api/runs/{id}/audit` | `pipelines:read` | Optional `offset`, `limit` (default 100, maximum 200) and `isNewestFirst`. Returns `RunAttemptModel[]` with camelCase outcomes (`rateLimited`), retry times, HTTP statuses, recorded operations and, where recorded, `sectionUrl` and `categoryId` (what was asked for) and `observedCategoryPath` (what the ad's own page named) |
| `GET /api/runs/{id}/steps` | `pipelines:read` | `RunStepModel[]`: each operation key's counts by state, input, output, elapsed time and first and last moment over all the run's attempts |
| `POST /api/content-sources/{id}/posts/query` | `posts:read` | `ContentSourcePostQuery` `{search, filters: {key: [values]}, sortType, limit, cursor}` plus an optional post ID; limit default 30, maximum 90. `ContentSourcePostPage` returns `items`, `nextCursor`, `matched`, `total`, `ignored`, `facets` and page size bounds |
| `POST /api/content-sources/{id}/processed/query` | `posts:read` | `ContentSourceProcessedQuery`, the same body without the post ID. `ContentSourceProcessedPage` returns `items`, `nextCursor`, `matched`, `total`, `ignored`, `facets` |

- `WorkType.PostPreviewCapture` writes the post addresses to the frontier; a preview is partial on paginated sources and
  full on feed sources.
- `WorkType.PostFollowUpCapture` opens each partially previewed post's own page from the saved discovery index; it is
  optional and runs after a preview.
- `WorkType.Sweep` is a complete enumeration, a refresh and a check, declared as three schedule rows.
- `DiscoveryWalkType`: `Resume` continues at the catalog cursor the last run left, and a finished cycle starts again at
  the first page; `Full` clears the cursor and reads every catalog page from the first to the last; `New` clears the
  cursor and stops at the first page that saves no new discovery (every listing on it is already held); the pipeline's
  request budget cuts neither `Full` nor `New`.
- `PipelineStageModel.Limits` holds what the stage's settings accept: the most posts in a batch (null on Post Preview
  Capture, which has none), the shortest interval, the longest request gap, the most parallel fetches, the longest title
  filter and model route. The schedule validator reads the same constants (`PipelineConstants`), so a client shows these
  and keeps no copy.
- `PipelineStageModel.Pending` counts open checkpoint pages, or on the Post FollowUp Capture stage the discoveries queued
  for a details capture (`detail_state` `pending`); `Failed` counts that stage's discoveries whose details capture failed
  (`detail_state` `failed`, parked ones included) and is null on the other stages.
- `PipelineModel.AutoOff` is the turn-off in force: the schedules a failure streak turned off and what ended it; null
  when there is none.

The general filter set (`ContentSourcePostQuerySelection`, `ContentSourceProcessedQuerySelection`) is one set for every source and
both tabs. Source- or domain-specific filters (rooms, price, event timing, extraction) belong to a product's thin
wrapper, not SCFD. No relevance filter exists: relevance is a subscriber's call from the tags (§ Source host).

- `search` (200 characters at most) finds text in the title (the link when untitled) or the post text, case-insensitively.
- `filters` maps a key to a list: values in one key are any-of, keys combine with AND; an empty list or a missing key
  is no filter. Keys (`ContentSourcePostFilterKeys`): `type` (the post kind on Posts: `event`, `listing`, `offer`, `news`,
  `promo`, `discussion`, `other`; the tags' subject type on Processed, which adds `none` and `unsure`), `section` (the
  Post FollowUp Capture section, or the publisher category where the adapter declares `publisherCategory`), `language`,
  `availability` (`live`, or `gone` when every verifiable link is gone; a suspect post is `live`). An unknown key is
  ignored and echoed in `ignored`; an unknown value matches nothing. Never a failure.
- `sortType` (`ContentSourcePostSortType`), each newest first: `posted` (default) is the publisher's date, falling back to first
  collected; `collected` is first collected; `deleted` is when the post went gone (the latest `scfd.post_links.gone_at`
  of the source's links), then gone posts without a time, then live posts by `posted`. Dates without an offset use the
  adapter's time zone, with Asia/Tashkent as the default.
- `matched` counts the search and the filters; `total` counts the source's posts (or processed posts) with no search
  and no filter. Facets come for `type`, `section`, `language` and `availability`, in that order; each counts the
  search and every selection but its own. Known options keep a fixed order, zero counts included, then options seen
  or selected beyond them, sorted; a selected option is always present.
- Search, filter and count run before pagination. A cursor continues the same tab, source, search, sorted filter lists
  and sort, and pins the reference time across pages.

---

## Source host

`Scfd.Api` serves every route above through Hosting, with the same policies and `{ data }` envelopes, plus
operator setup (`Scfd:Sources:Audience` `internal` only):

| Method | Route | Policy | Result |
|---|---|---|---|
| GET | `/api/ocharo/content-sources/presets` | operator `tenants:manage` | default preset keys, names, seeds |
| GET | `/api/ocharo/content-sources/registry` | operator `tenants:manage` | `{ format, reviewedOn, contentPublishers }`; a read neither provisions nor fetches |
| POST | `/api/ocharo/content-sources/setup` | operator `tenants:manage` | `{ tenantId, contentSources: [{ contentSourceKey, seed, contentPublisherId, channelId, eventFamily?, contentSourceId, pipelineId, subscriptionId, subscriptionStatus, schedulesLeftOff }], selectorSubscriptionId?, selectorStatus?, selectorVersion?, skipped }` |

- For a source with a pipeline plan, both setups switch the planned pipelines and never create one: a target the sync has not
  stored answers `Conflict`. `shouldEnableSchedules` turns on what the plan declares, except a schedule with a `turnedOffAtUtc`
  (`schedulesLeftOff`). A subscription an operator suspended or archived stays as it is (`subscriptionStatus`,
  `selectorStatus`) and is never replaced. `skipped` names the catalog entries an operator turned off, which a setup that
  names none leaves alone.
- The registry (`sources/Module/Ocharo/ocharo-event-sources.json`, [review](../research/ocharo-source-registry.md))
  lists each publisher, its channels and each channel's collection mode: `reader` (installed reader), `provider`
  (installed opt-in integration; credentials and publisher access required), `planned`, `manual`, `reference`. Rank
  measures relevance, not readiness; only owned channels with an installed collector can be provisioned.
- Setup takes `{ shouldEnableSchedules: false, shouldIncludeInstagram: false, contentPublisherIds?: string[], shouldSetSelector: false, shouldResetSelector: false }`;
  `shouldSetSelector` provisions the one `ocharo-events` selector subscription (`sources/Module/Ocharo/ocharo-selector.json`) and
  keeps a client's edits, `shouldResetSelector` also writes the file's selector over it, and a reset without
  `shouldSetSelector` is refused. Setup provisions only the routes the release registers
  (`OcharoRegisteredSources.Current`: Afisha's websites), so `shouldIncludeInstagram` adds none. Without
  `contentPublisherIds` it takes their default channels; explicit IDs select every registered channel of those publishers.
  An unknown publisher, or one with no registered channel, fails before any row is written.
- Setup creates missing identities and keeps existing rows, cadences and keys. New Ocharo website captures run on their
  profile's cron cadence (default 01:00, 07:00, 13:00 and 19:00 Asia/Tashkent) when enabled; existing pipelines keep their
  rows, plus a daily link check for individual-link sources; Instagram schedules start disabled. A pipeline setup declares
  has AI off; a source that does not obey robots, or an Ocharo pipeline with AI on, answers `Conflict` for operator review.
  The host verb `ocharo setup|status`: `engineering/deployment/deployment.md` § Provisioning Ocharo on a target.
- Subscriptions request `wod.event.v1` with filter `ocharo-fashion-v1` and context `catalog=ocharo-fashion`,
  `contentPublisher`, `contentSourceChannel` and optional `eventFamily`. Existing subscriptions keep their IDs and context; the
  setup response maps them to publishers. Each observed event keeps its own source link; publishers never auto-merge
  editions.
- `ocharo setup --selector [--selector-reset]` (and `shouldSetSelector` / `shouldResetSelector` on the setup route) ensures the tenant's one
  selector subscription `ocharo-events` from the shipped selector file over the pool's publishers: created when absent,
  kept as is when present (a client's edits survive), reset to the file only with `--selector-reset`; the response adds
  `selectorSubscriptionId` and `selectorVersion`. § Subscription selectors.
- `media` `[{ type, url, fileRef, hash, width, height, role }]` lists the post's media with the source `url`, the credit link
  every consumer shows. `fileRef` is the Files file id (GUID, `D` form) of SCFD's copy of an `image`, filled when a page is
  pulled from the source-asset copy, and `null` for an image not copied yet, for any other kind and on a host that copies
  none (additive; golden `13-image-copied.json`). A copy made after an event was pulled arrives with the post's next event.
- The event payload keeps canonical source provenance in `links` and registration/ticket/other URLs in
  `contentLinks`. Dates keep their precision and evidence. `starts` and `ends` are `{ value, precisionLevel, certaintyType }`;
  `certaintyType` is `stated` for a date the post states and `estimated` for one the extraction pass estimated from an
  undated post (S17, `../development/extraction.md` § Estimated dates; additive). A stated date always replaces an
  estimate. An application deadline a reader states travels in the
  top-level `deadlines` list (additive to `wod.event.v1`; `[]` when none is stated):
  `{ kind: "application", value, precisionLevel, raw, status: open | closed | unknown }`, copied by the source's
  `IApplicationDeadlineMapper` from `schemaOrg.craftfair.applicationDeadline` (status from its badge),
  `schemaOrg.uzexpocentre.applicationDeadline` and `schemaOrg.afisha.applicationDeadlineEvidence.date`. The namespaces stay
  as recorded, with participation evidence;
  missing eligibility, fees or routes are unknown. Afisha/ANONS articles without an event announcement stay raw posts
  outside this stream.
- No relevance verdict (decided 2026-11-30): neither `wod.post.v1` nor `wod.event.v1` carries `classification`, and
  no read or filter key exposes one. Whether a post is relevant depends on the tags and filters each subscriber uses and
  changes with them, so it is the subscriber's call (`../development/post-tags.md` § No relevance verdict).
- The top-level `kind` is the event kind: the `formatType` of a done `extract-event` answer about the post's tagged title and
  text (`runway`, `trade-fair`, `exhibition`, …), null without one or when the answer was unsure. Its home is the
  envelope's own `PostEnvelope.FormatType` (`formatType` on `wod.post.v1`, omitted when null), which the extraction
  overlay writes on every resolve. A tags-only revision reads `kind: null` (golden `11`, `12`). Events maps an unknown or
  null kind to its own default.
- Filter `ocharo-relevance-v1` passes what `ocharo-fashion-v1` passes plus a post the model tagged `type:event` and
  `domain:style-fashion`, both tier `SmallModel` with a score of 0.5 or above: the posts the retired verdict passed for
  Ocharo's pair. The key stays, since stored subscriptions name it; no subscription uses it until the selector (S09).
- `titles` `[{ text, language: "en", machine: true }]` follows `title` (additive to `wod.event.v1`): SCFD's English title
  for the post, from the `title_en` of the newest done `post-tags` answer (`extras.postTags.titleEn`, trimmed). It is
  absent, never `null` or `[]`, for a post with no answer or an answer without one, so such a post keeps its earlier
  bytes. `title` stays the source's verbatim text in the post's `language`; `machine: true` marks a model's translation,
  which a consumer shows for an `en` reader or as a fallback and never as the source title. It can repeat `title` for a
  post already in English. A revision carries the title of the answer in force when it was written: the revision that
  writes the tags carries it, later captures keep it until a new answer replaces it, and a
  revision before any answer has none (golden `12-english-title.json`; `11-estimated.json` carries it from its tagged
  revisions on).
- The host writes nothing to Events or Desk and promotes no candidate; Events pulls and classifies (events-integration #53).
- `ICaptchaSolver` and the IP broker JSON protocol: [integration-providers.md](../research/integration-providers.md).
  No provider credential reaches registry rows, captures or delivery.

### AI operator controls

With shared AI on (`Scfd:Processing:Ai:Enabled`, `internal` only), the host serves the AI passes' operator controls,
each mirrored by a `processing` verb, and mounts the AI module's own API
([ai-operations](../development/ai-operations.md)):

| Method | Route | Policy | Result |
|---|---|---|---|
| POST | `/api/processing/reruns` | `harvest:manage-storage`: operator only, no scope | `PostRerunModel`: `202` with `runId` and its status route, or `200` for `isDryRun`; queued, skipped and refused counts and a cost estimate per use case |
| GET | `/api/processing/reruns/{runId}` | the same | `PostRerunStatusModel`: the counts it queued with and, per work kind, the rows still waiting, running or retrying, and the parked ones: given up at their 12th charged failure until a new text, a re-run or a backfill queues them again |
| POST | `/api/processing/eval-sets` | the same | `PostEvalSetModel`: a seeded sample of stored posts added to an AI eval set |
| GET | `/api/processing/status` | the same | `PostProcessingStatusModel`: the parked posts per use case |
| GET | `/api/processing/budget` | the same | `BudgetReading`: the window's AI spend against its limit |
| any | `/api/ai/*` (`MapAiApi`) | `harvest:operator`: a live SCFD operator, and each route's own `ai.*` scope, which an operator holds | the AI module's use cases, prompts, labels, prices, runs, inference log, eval sets, eval runs and reports |

- A tenant key reaches none of them (`403`); without shared AI, `api/ai` is not mapped (`404`) and the two processing
  `POST` routes refuse (`409`).

### Marketplace sources

- `AddScfdListingContentSources` composes the OLX reader and content package, the `marketplace-listing-v1` delivery filter
  and marketplace setup and imports. Setup provisions only the sites the release registers
  (`MarketplaceRegisteredSites.Current`: OLX), so what follows about Domtut, Joymee and BirBir describes readers and profile
  searches that no setup creates. Listing posts skip the fashion-event filter. The filter passes a listing and asks to go
  without tag-only revisions: a `post.changed` whose revision differs from the one the subscription last received only in
  `tags`, `formatType`, `extras.postTags` and `extras.listingAi` is not delivered (a model's tags, a backfill's rule tags);
  a changed title, text, price, date, media or state still is, and so is another set of links, as a merge leaves it
  (`IDeliveryPostFilter.ShouldIgnoreTagOnlyUpdate`).
- A marketplace profile (`MarketplaceProfiles`) names a consumer's tenant, saved searches, cadence,
  run budget and key name. Setup applies it idempotently, like Ocharo's, through the `marketplace setup|status` verb
  and operator routes (`internal` only):

| Method | Route | Policy | Result |
|---|---|---|---|
| GET | `/api/marketplace/profiles` | operator `tenants:manage` | the reviewed profiles; a read neither provisions nor fetches |
| POST | `/api/marketplace/{profile}/setup` | operator `tenants:manage` | `{ profile, tenantId, searches: [{ key, url, contentSourceId, pipelineId, subscriptionId, isImportOnly, canCapture, subscriptionStatus, schedulesLeftOff }], consumerKey?, skipped }` |
| GET | `/api/marketplace/{profile}/status` | operator `tenants:manage` | each search's pipeline with its schedules, its subscription and the active key count |
| POST | `/api/marketplace/{profile}/searches/{search}/listings` | operator `tenants:manage` | imports one authorized rental into its tenant's subscription; `Conflict` while that subscription is not active |

- Setup takes `{ shouldEnableSchedules: false, shouldIssueKey: false, shouldRotateKey: false }` and no model option: the
  sync stores a new source in the instance's default mode (`off` unless set, § Registration), a repeated setup keeps the
  mode a source holds and setup refuses an import-only source whose mode is not `off`. The mode decides what the AI passes
  do with Haven's ads (§ Listing delivery). One
  pipeline and one `wod.post.v1` subscription per search, context `catalog` and `search`. The consumer's tenant key holds `events:read` only;
  `consumerKey.secret` is present only in the response that issued it. Haven's profile and target steps:
  `engineering/deployment/deployment.md` § Provisioning Haven on a target.
- OLX implements `IFetchDestinationPolicy` and `ILinkAvailabilityReader`: initial and redirected requests stay on
  supported public routes; known-link checks validate the ad ID, explicit unavailable markers and matching native
  status. An unknown layout, challenge or unrelated redirect stays inconclusive; search windows never establish
  disappearance. [OLX review](../research/olx-source-review.md)
- Domtut reads the server-rendered new-build catalog (`/catalog-nedvijimosty`) and complex pages, keyed by the page's
  numeric post ID; its `/filter/` searches, rent included, are JavaScript shells and are not fetched. A redirect to
  `/404`, which robots.txt disallows, stays inconclusive. `sources/Domtut/domtut.md`
- Haven's `birbir-collection` uses a separate site pipeline and private subscription with the BirBir collector.
  Its source capabilities declare `sourceFieldsSchema`, the JSON Schema for the `birbir.ad.v1` listing envelope.
  [BirBir reader](../codebase/scfd.backend-services/sources/BirBir/birbir.md)
- Haven's `birbir-apartments-rent` and `domtut-apartments-rent` searches are restricted to imports. Setup reports
  `isImportOnly: true` and creates no schedules for them. Import requests carry `externalId`, `url` and `title`;
  `description`, `priceText`, `city`, `district`, `sellerName`, `publishedAt`, `attributes` and `imageUrls` are optional.
  Use content supplied or licensed for the private Haven tenant. A repeat with identical content reuses its capture.
- `joymee-apartments-rent` reads the public Joymee JSON catalog and confirms the listing is an active Tashkent
  apartment for long-term rent on each detail response. Delivery carries the public website URL in `joymee.ad.v1`.
  Joymee captures run on an interval when enabled. Link availability checks are disabled for this reader.

### Listing delivery

A done `extract-listing` answer reaches a product inside the subscriptions it already reads, as `post.extracted` with the
answer in `base.extras.listingAi`. Haven's key keeps `events:read`: the answer needs no new route, scope or key. Only a done
listing answer delivers: a failed or unavailable one, an `extract-event` one, one about a title and text the post has
since changed, and one that read an older revision than the stored answer raise nothing.

- **The event.** `type` `post.extracted`, `postId`, `reason` `ingest`, `revision` the post's own at the time (an answer adds no
  revision), and `data` the post's snapshot as `post.new` carries it (`wod.post.v1`: `base`, `links` with `captureId`,
  `externalKey` and `sourceFields`) with `base.extras.listingAi` added. The stored post and its `post.new` and
  `post.changed` snapshots never hold the answer.
- **Who gets it.** A channel subscription, a marketplace search's `marketplace-listing-v1` one included, that already holds
  the post (the newest content event of it, `post.new`, `post.changed`, `post.extracted` or `post.unmatched`, is not a
  `post.unmatched`) and whose section and filter the post still passes. A failing or absent filter sends nothing, so an answer never raises
  `post.unmatched` there. A selector subscription judges the post without the answer; one that lacks the post as it is gets
  that event first, never the answer inside it (§ Deliverability). A subscription that never held the post gets nothing: an apartment's
  answer does not reach the houses search, whose pipeline never found that ad. A subscription with no filter receives `post.extracted`
  like every other event type, as long as it already holds the post.
- **A post that arrives after its answer.** A channel subscription that first gets a post whose answer is stored, because its
  pipeline finds the ad now, the ad came back or a write makes it pass, receives that answer right after the post. The
  answer must be about the post's current title and text, and the filter must pass. A backfill and a selector
  subscription receive the post alone.
- **`extras.listingAi`.** Seven keys, none about contacts: the prompt never saw a phone, the answer has no field for a name or
  contact, and a contact the model invents is removed with a flag.

| Key | Holds |
|---|---|
| `schema` | `extract-listing@2`, the answer's code schema (`development/extraction.md` § Answers); a later shape changes the number |
| `promptVersion` | the prompt version that answered |
| `model` | `{provider}/{model}` that answered |
| `costMicroUsd` | the answering run's cost in millionths of a dollar, `0` for an answer from the cache or one sent from the store to a later finder; the AI inference log is the record |
| `revision` | the post revision the answer read: the captured revision it answered |
| `answer` | the checked `extract-listing@2` answer: offer, price with period, unit, location, author type, `rentalTerms` with their quotes, and the rest of the schema |
| `flags` | `[{ field, reason, proposed }]`: the model's and the checks', so a quote that failed or an `unsure` pick shows |

```json
{
  "eventId": "01934c7e-0000-7000-8000-000000000001",
  "itemId": "9f2c…",
  "subscriptionId": "01934c7d-0000-7000-8000-0000000000a1",
  "type": "post.extracted",
  "postId": "01934c7d-0000-7000-8000-0000000000b1",
  "revision": 1,
  "reason": "ingest",
  "context": { "catalog": "haven-rent-res", "search": "apartments-rent" },
  "data": {
    "id": "01934c7d-0000-7000-8000-0000000000b1",
    "revision": 1,
    "base": {
      "type": "listing",
      "title": "2 xonali kvartira",
      "tags": [
        { "tag": "type:listing", "tierLevel": "rules", "version": "section-implied@1" },
        { "tag": "domain:real-estate/apartments", "tierLevel": "rules", "version": "section-implied@1" },
        { "tag": "domain:real-estate", "tierLevel": "rules", "version": "section-implied@1" }
      ],
      "extras": {
        "listing": { "…": "the deterministic housing-listing@1 projection, as on post.new" },
        "listingAi": {
          "schema": "extract-listing@2",
          "promptVersion": 3,
          "model": "anthropic/claude-haiku-5-5",
          "costMicroUsd": 1180,
          "revision": 1,
          "answer": {
            "propertyType": "apartment", "offerType": "rent",
            "price": { "amount": 500, "currencyType": "usd", "periodType": "month", "negotiable": false, "evidence": "Narxi 500 USD oyiga" },
            "item": { "rooms": 2, "…": "…" },
            "rentalTerms": { "deposit": { "status": "present", "claims": [{ "evidence": "Depozit: 500 USD", "value": { "amount": 500, "currencyType": "usd" } }] }, "…": "…" },
            "author": { "type": "owner" },
            "flags": []
          },
          "flags": []
        }
      }
    },
    "links": [{ "captureId": "…", "externalKey": "ID…", "sourceFields": { "schema": "olx.ad.v1", "…": "…" } }]
  }
}
```

- **Ordering.** A subscription's log orders by commit. `post.new` is written with the capture, before a worker stores
  the answer; a subscription that first gets the post later receives a stored answer right after that first event.
  Section-implied tags are part of the capture's write: an OLX ad's `post.new` already
  carries them, and no tag-only `post.changed` follows. A `post.changed` for a new title or text can come before or after the
  answer about the older text: the answer describes the text of its own `listingAi.revision`, and when the new text is
  extracted a further `post.extracted` follows with the higher `revision`. A revision that only moved the tags raises no
  `post.changed` for a `marketplace-listing-v1` subscription, whatever wrote them: a model-tagged source of the profile, or a
  `post-tags backfill` giving an OLX ad stored earlier its rule tags, raises the post's revision but nothing is delivered to Haven.
- **Idempotency.** Delivery is at least once. The item id of an answer is
  `sha256("{postId:N}:{revision}:post.extracted:ai{promptVersion}:{model}")`, with `:r{answerRevision}` after the model when
  the answer read an earlier revision than the event's, as after a price that moved while the model was asked. It is one
  event per post revision, answer revision, prompt version and model, so a replay of the same answer writes nothing, and a
  re-run by another prompt version or model (a stronger model re-running a flagged answer) arrives as a second
  `post.extracted` at the same revision. The plain `post.changed` or `post.unmatched` that an answer sends a selector first
  takes the same suffix and the write's time, so it is never dropped as one a write or an earlier answer sent; a `post.new`
  takes none. A consumer dedupes by `itemId` and applies an answer by `(postId, listingAi.revision)`, the newest event
  winning; applying one twice changes nothing.
- **When it runs.** Per source mode (`development/extraction.md` § When it runs): `auto` queues extraction on the write,
  `manual` only a named run, `off` never. The demand must want the pair: Haven's `listing` + `real-estate`.

---

## Wire

- Enums travel as camelCase labels (`needsAttention`, `onDemand`); durations as ISO 8601 (`PT1H`); nulls are omitted,
  except inside a `wod.event.v1` payload, which writes them.
  A field with its own converter differs: event types (`post.new`) and key scopes (`pipelines:read`) spell their own names,
  `passType` and `useCaseType` are kebab-case, `lastCheckRunType` snake_case, and `lastCheckOutcomeType` and
  `lastChallengeType` PascalCase.
- A refused request answers one problem body: `messageKey` is the error's stable key, `params` holds the arguments of its sentence
  by name, `detail` follows the caller's `Accept-Language` (`en`, `ru`, `uz`), and `errors` holds `{ property, code, message, params }` for each refused field, by its
  camelCase path, from a validator or from model binding alike ([errors](../codebase/scfd.backend-services/packages/Abstractions/Errors/errors.md)).
  The `message` of a run, an attempt, an operation and a refusal and a stage's `readinessError` follow `Accept-Language` too.
- Labels and descriptions follow the caller's language too, in the same field: a publisher's `description`; the `message`, section
  labels, schema texts and filter labels of a source's capabilities; the section labels of its overview; `publisherCategory` (its key is `publisherCategoryKey`) and the facets of posts; the domain labels of
  processed posts and a subject's `primaryDomainLabel`; a stage's section and processor labels. Names stay as stored, and the key beside a label never
  changes. `Content-Language` names the answer's language, and `Vary: Accept-Language` keeps caches apart
  ([where each text comes from](../codebase/scfd.backend-services/packages/Abstractions/Localization/localized-texts.md)).
- A capture whose `extras.listing` holds a number or comma-separated labels in an enum field answers 400 and stores
  nothing.
- Dictionary keys are camelCased on write (`JsonOptionsConstants.Default`): step keys are lowercase by rule, but any
  consumer-supplied dictionary (a subscription's `context`) loses a leading capital.
- `StrictEnumConverter` refuses unknown names, integer values and, for an enum without `[Flags]`, comma-separated names;
  the framework's string enum converter does the writing and the name matching, but alone it also reads `"off,gaps"` as
  the members combined, which can be a third member.
- A generated JSON schema loses the value list of an enum read through `StrictEnumConverter`, so options that build a
  schema keep the framework's converter and read through a `ReadCopy` of themselves.
- `KebabCaseEnumConverter`, `SnakeCaseEnumConverter` and `PascalCaseEnumConverter` apply the same strict rules in kebab-case,
  snake_case and the declared case.
- `SnakeCaseEnumConverter` takes its names from `SnakeCaseNames`, as the store does: a digit is a word (`V2` -> `v_2`).
  A native column's labels come from Npgsql's own rule, so a mapped enum holds no name the two spell differently.
- `EnumNameListConverter` reads a name in any case with surrounding spaces ignored; it refuses a number, an unknown name or
  several names in one element, because the shared string enum converter combines a comma-separated element into another
  member. A value outside the enum is written as its number, which the reader refuses, so a client gets the server's answer.
