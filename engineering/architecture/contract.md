# wow-two-sdk-beta.scfd — Contract

*Last updated: 2026-11-30*

> Everything in `packages/Abstractions`: the registry broker every form implements, and the seams the engine lanes and
> source readers build against. Interfaces and models only — no DI, options or I/O. Rules:
> wow-two-ws/conventions/development/capability-forms.md § Contract. The source host's own routes: § Source host.

---

## Registration

`IRegistrationBroker` (`Registration`) — tenants, their API keys, containers, sources and their groups, and pipelines.

| Member | Returns | Failures |
|---|---|---|
| `RegisterTenantAsync(TenantRegistration)` | `TenantModel`; slug trimmed and lowercased | `Validation` slug or name · `Conflict` taken slug |
| `GetTenantAsync(id)` · `ListTenantsAsync()` | the tenant · every tenant by slug | `NotFound` |
| `IssueApiKeyAsync(tenantId, ApiKeyIssue)` | `IssuedApiKeyModel`: the secret once, `hv_` + 32; only its SHA-256 is kept | `NotFound` tenant · `Validation` name, operator or unknown scope, past expiry |
| `GetApiKeyAsync(keyId)` · `ListApiKeysAsync(tenantId)` | metadata and prefix, never the secret | `NotFound` |
| `RevokeApiKeyAsync(tenantId, keyId)` | the key, revoked; idempotent | `NotFound` when the tenant holds no such key |
| `RegisterContainerAsync(ContainerRegistration)` | the pool (no tenant) or a private container (one tenant) | `Validation` owner · `NotFound` tenant · `Conflict` second pool, taken external ref |
| `GetContainerAsync(id)` · `ListContainersAsync(tenantId?)` | one · a tenant's or every container | `NotFound` |
| `RegisterSourceAsync(SourceRegistration)` | `SourceModel`; handle normalized per family, permissive posture defaults | `NotFound` container · `Validation` handle, authority, retention class, check policy, capability policy · `Conflict` handle |
| `GetSourceAsync(id)` · `ListSourcesAsync(containerId)` | one · by family and handle | `NotFound` |
| `UpdateSourceAsync(id, SourceUpdate)` | `SourceModel` with its display `name`, `groupId`, optional master `paused` state and `modelProcessing` mode (`off` · `manual` · `auto`; the older `aiAllowed` sets `auto` or `off`); an omitted value keeps what is stored, a blank name clears it, `clearGroup` ungroups | `NotFound` source, group · `Validation` name over 200, a group of another container, a group with `clearGroup`, `aiAllowed` disagreeing with `modelProcessing` · `Conflict` master-pause change on an unavailable or retired source |
| `DeclareSourceGroupAsync(SourceGroupDeclaration)` | `SourceGroupModel`; a name the container holds in any case returns that group unchanged | `NotFound` container · `Validation` blank or long name, description over 1000 |
| `ListSourceGroupsAsync(containerId)` | the container's groups, by name | `NotFound` |
| `SourceGroupModel.shortName` | nullable display name, 1-40 characters, omitted when null; the group `name` stays the identity key that setup and selectors match on | `Validation` over 40 characters |
| `DeclarePipelineAsync(PipelineDeclaration)` | `PipelineModel` with its schedule rows; `active` over an open or granted source, else `pendingApproval` | `NotFound` container, source · `Validation` source of another container, denied source, filtered source without scope, schedules, step overrides, limits · `Conflict` same `(container, source, scope key)` |
| `GetPipelineAsync(id)` · `ListPipelinesAsync(containerId)` | one · oldest first | `NotFound` |
| `UpdatePipelineAsync(id, PipelineUpdate)` | replaces name, full scope and schedules; sets each limit `Limits` states and keeps the rest; retains IDs/history, lifecycle and queued plans; omitted kinds disabled | `NotFound` pipeline · `Validation` as declaration, `maxPages` outside 1–50 · `Conflict` duplicate scope |

- Normalization: web handles reduce to their IDNA host; Telegram handles become `tg:{username}`; the scope key is `*`
  for the whole source, else the normalized URL (sorted query, no fragment) and the parameters sorted by name.
- Posture switches ship permissive (`permission` open, `modelProcessing` `auto`, `poolShareable`, `robotsPolicy` obey); a
  ban or a takedown is one row's update. `posture` is required and gates nothing.
- A source's `groupId` is optional here, but the registries always declare a group per source, a lone one included
  (`../development/source-catalog.md` § Every source has a group).
- `modelProcessing` (`ModelProcessingMode`, migration `016`): `off` sends nothing to a model; `manual` queues nothing on
  its own, but a re-run naming posts or listing sources, an eval item or a Post Content Processing stage started by hand may; `auto` also queues on
  every write and lets scheduled Post Content Processing stages run. `SourceModel.aiAllowed` stays on the wire, true unless the mode is
  `off`; on a registration or an update `aiAllowed` `true`/`false` maps to `auto`/`off`, and `modelProcessing` wins.
  A post takes the strictest mode of the sources supplying its title and text (`../development/ai-operations.md`).
- `paused: true` persists `SourceState.Paused`; `false` resumes an active/paused source without changing permission,
  individual pipeline states or schedule rows. The source update shares the scheduler transaction lock. Pausing is
  accepted while runs are active: the scheduler queues nothing, a manual start is refused (`Forbidden`) and the work
  of a run that has not started stays queued until the source resumes. A run that already started (`running`, or
  `paused` for a provider cooldown) finishes its queued work and ends with its usual status; stopping it still
  cancels it. A challenge, block or rate limit pauses the host or its lane (`scfd.host_state`,
  `scfd.host_lane`), never the source state, and holds every run's work, a started run's included, until the pause
  ends. Display-name and group changes with `paused` omitted preserve the source state. The existing
  source-management route and access policy apply; this is not a pipeline bulk-enable operation.
  `ScfdEngine.UnpauseHostAsync` (the `pipelines unpause-host` host verb) is a Module-only operator write, not an
  `IRunBroker` member: under the host's fetch lock and the scheduler lock it clears a host's lane pauses and failure
  streaks and its `host_state` pause, and returns the old values.
- Schedules: one row per kind of `capture` · `postPreviewCapture` · `refresh` · `check` · `metrics` (a sweep is three rows);
  `interval` ≥ 5 min, `cron` five or six fields, `adaptive` min and max, IANA zone (default `Asia/Tashkent`), optional
  daily window. `nextDueAtUtc` stays null until the scheduler computes it.
- Step overrides and capability policies set a step's lane and monthly cap (never negative); a policy adds the source's
  monthly cap. Step keys and lanes match `StepConstants.KeyPattern`.

| Form | Implementation | Wire |
|---|---|---|
| 1 | `ModuleRegistrationBroker` (Module) | in process, over the `scfd` registry tables |
| 2/3 | `ApiRegistrationBroker` (Client) | `RegistrationRouteConstants` routes, `{ data }` envelope, key in `X-Api-Key`; 400 → `Validation`, 401, 403, 404, 409, else `ExternalUnavailable` |
| fe | `createRegistryClient` (`fe-scfd/kit`) | the read routes: containers, sources, pipelines |

- Conformance: `RegistrationBrokerConformance` (`packages/Testing`) runs against the module, the client (in-process
  host, or `CONFORMANCE_BASE_URL` with `CONFORMANCE_API_KEY`) and `FakeRegistrationBroker` — `tests/Scfd.Tests.Conformance`.

---

## Access

| Route | Policy | A tenant key sees |
|---|---|---|
| `api/tenants` · `api/tenants/{id}/api-keys` · `api/api-keys/{id}` | `tenants:manage` | nothing (403) |
| `POST api/containers` · `POST api/sources` | `containers:manage` · `sources:manage` | nothing (403) |
| `GET api/containers` · `GET api/sources` | any live key | the pool and its own tenant's |
| `POST api/pipelines` | `pipelines:manage` | its own private containers; the pool is 403 |
| `PUT api/pipelines/{id}` · `PUT api/pipelines/{id}/stages` | `pipelines:manage` | edits its own private pipelines and their stages; the pool is 403 (404 on `/stages`) and foreign pipelines are 404 |
| `GET api/pipelines` | `pipelines:read` | the pool and its own tenant's; another tenant's is 404 |
| `PUT api/pipelines/{id}` with `limits` | `pipelines:manage`, operator | nothing (403); the same edit without `limits` follows the row above |
| `POST api/sources/groups` · `PUT api/sources/{id}` · `PUT api/sources/{id}/reading` | `harvest:manage-sources`: `sources:manage` held by the operator | nothing (403), a browser session's `sources:manage` included |
| `PUT api/groups/{id}` | `harvest:manage-sources`, as the source rename; body `{ "shortName": string\|null }`, answers `{ "data": <group> }` | nothing: 400 over 40 characters, 404 unknown group, 403 non-operator key, 401 no key |
| `GET api/sources/overview` · `GET api/sources/groups` · `GET api/sources/{id}/summary` | `pipelines:read` (no `sources:read` exists) | the pool and its own tenant's; another tenant's is 404 |
| `GET api/sources/{id}/posts` · `POST api/sources/{id}/processed/query` · `GET api/sources/{id}/processed/{postId}` · `GET api/posts/{id}/revisions` | `posts:read` | sources and posts of the pool and its own tenant's; another tenant's is 404 |
| `GET api/subjects` · `api/subjects/{id}` · `api/subjects/{id}/posts` · `api/subjects/calendar` · `api/subjects/events` | `posts:read` (no `subjects:read` exists) | subjects of the pool and its own tenant's containers; another tenant's container, or a subject of another container, is 404 |
| `GET api/sources/available?containerId` | `posts:read` | available registered sources and their groups from one visible container |
| `GET api/posts/{postId}?containerId` | `posts:read` | the canonical post and its links within a visible container |
| `PUT api/subscriptions/{id}/selector` · `PUT api/subscriptions/{id}/state` · `POST api/subscriptions/preview` | `subscriptions:manage` | its own tenant's subscriptions and containers (a preview names the caller's own tenant); another tenant's subscription or container is 404 |

- Keys: Identity.Auth `Identity/ApiKeys` (`ApiKey` scheme, no local pass); `/api/system/status` stays open.
- The operator key (`Scfd:Operator:ApiKey`, `ScfdModuleOptions.OperatorApiKey`) holds every scope and no tenant;
  it comes from a host file or the vault. Tenant keys hold `ScfdScopeConstants.TenantScopes` only.
- Optional browser sessions use Identity.Client's BFF and an explicit organization-to-tenant binding. Granted
  `harvest:{scope}` permissions become SCFD scopes, excluding `tenants:manage` even for organization owners.
- Bound sessions can read their own tenant metadata and create their own private containers/sources when granted
  `containers:manage` / `sources:manage`. They cannot issue keys, create tenants, write the shared pool or read a
  foreign tenant. Existing tenant API-key restrictions in the table remain unchanged.
- Cookie writes require the session-bound `X-Csrf-Token`. An explicit service credential selects API-key auth even
  when invalid; a cookie cannot rescue an invalid key. API calls return 401/403 rather than an HTML sign-in redirect.
- The anonymous `/api/console/access` probe describes mode and authorized visibility without returning credentials.
- Post search requests, evidence and provider setup are described in [Search](../codebase/scfd.backend-services/packages/Module/Search/search.md).

---

## Engine seams

The lanes of v0.1 implement these in `packages/Module/{Lane}/`; the named source readers under `sources/` implement
the step contract. Every type references the BCL and the kernel only.

| Seam | Namespace | Implemented by | Called by |
|---|---|---|---|
| `ISourceAdapter` → `AdapterDescriptor` (`StepDescriptor`, plans per `WorkKind`, optional `SourceMediaHosts` for image domains beyond the source's own host) | `Steps` | Readers lane (generic family adapters) · `sources/*` (named sources) | Engine |
| `ISourceConfigurationProvider` → `SourceConfigurationModel` | `Sources` | Optional adapter metadata: scope schema and local readiness | Authorized source-capabilities API and shared UI |
| `IStepBroker.ExecuteAsync(StepItem, IStepContext)` → `StepResult` | `Steps` | the same adapters, one broker per step | Engine |
| `IStepContext` (`ResolvedPlan`, `Observe(StepSignal)`) | `Steps` | Engine lane (iteration 3) | step brokers |
| `StepRequirements` (`RenderNeed`, `MinDelay`) | `Steps` | vocabulary | adapters, Engine |
| outcomes: `FetchOutcome` · `LinkSignal`, `LinkObservation` · `RunReason` | `Fetching` · `Readers` · `Runs` | vocabulary | adapters, Engine, Posts |
| `IFetchClientFactory` — direct clients, one user agent, a run's cookie jar | `Capabilities.Fetching` | Fetching lane (iteration 2), inline in `Module/Capabilities/` over core `Http/Safety` | Engine |
| `IFetchTransportFactory` → `IFetchTransportLease` | `Capabilities.Fetching` | direct default; explicit route/session providers in `sources/Integrations` | fetching policy handler, after permission/pause gates |
| `IChallengeDetector` (`ChallengeProbe` → `ChallengeVerdict`: challenge, block or rate limit; `ChallengeKind`) | `Capabilities.Challenges` | Fetching lane (generic) · adapters (their own) | step brokers |
| `IBrowserRenderer` | `Capabilities.Rendering` | declared, unbound in v0.1; a step that needs it reports `capabilityUnavailable` | Engine |
| `ICaptureReader` → `CaptureReadResult` (`Capture`, `DiscoveredUrl`) over `FetchedDocument` | `Readers` | Readers lane (iteration 4) | step brokers |
| `IPostExtractor` → `PostEnvelope` (`wow2.post.v1`) | `Extraction` | Extraction lane (iteration 5) | Engine |
| `PostState` · `LinkState` · `LinkRole` | `Posts` | Posts lane (iteration 6) over its tables | Delivery, console |
| `SubscriptionModel` · `DeliveryEvent` · `DeliveryEventTypes` · `CursorPage<T>` | `Delivery` | Delivery lane (iteration 7), which declares the subscription broker | consumers |

- A challenge, a block or a rate limit is a `FetchOutcome` the run records, and the host backs off. The generic engine
  never automatically retries through another route or submits a challenge. The source host may explicitly configure
  proxy/IP and supplied account-session leases, plus a source-aware challenge client. Provider failure never silently
  falls back to direct HTTP. Route secrets do not enter captures or delivery.
- A lease owns its client and account/IP reservation until disposal, including robots and allowed redirects. Leased
  sessions do not share cached bodies. A fixed proxy route's client is the exception: it is shared by the route's fetches and
  disposed with the factory, and `IFetchTransportLease.CachesRobotsByRoute` lets a route with no session read each host's
  robots once. The direct factory remains the default.
- The renderer serves pages that show their content only through JavaScript, never a challenge.
- The schema in the SQL migrations is the shared seam between lanes: `001-baseline`, `002-drop-escalation` (no
  ladder), `003-fetching`, `004-posts-delivery`, `005-subscription-filter`, `006-source-groups` (source groups, display
  names, the post revision log), through `011-taxonomy` (the IAB 3.1 category tree), `012-post-tags` (tagging answers
  and the post work queue), `013-post-extractions` (Layer 2 answers and their queue kinds), `014-entities` (subjects,
  occurrences, relations, keep-apart pairs, unsure flags and the `subject-resolve` queue kind) and `015-entity-events`
  (the subject change feed). Each lane maps the tables its folder's lead doc names.
- `028-group-short-name` adds the nullable `shortName` to source groups. `POST api/sources/groups` accepts an optional `shortName`, set on create or when the stored one is null, and never overwrites a non-null one. `PostSearchSourceGroup(Id, Name)` does not carry `shortName` yet.
- `Capture.ContentProjection` drives the content hash; a capture row exists only when it changes.
- Source readers can retain their versioned native field envelope in page metadata's `sourceFields`; extraction
  preserves it under `PostEnvelope.Extras["source"]`. Original publisher labels use `SourceTags`, independently
  of the shared-vocabulary `Tags`. Source snapshots and mapped values are inspectable without executing native HTML.
- `Tags` also carries the Layer 1 `post-tags` answer, tier `SmallModel`, beside any mapped tags: `type:{subjectType}`
  (`event` · `listing` · `none`), `domain:{node}` for each IAB 3.1 node and its ancestors (`domain:style-fashion`,
  `domain:style-fashion/womens-fashion`), `topic:{slug}` (open English topics), version `post-tags@{promptVersion}`,
  score = the answer's confidence; `Extras["postTags"].titleEn` holds the English title. The taxonomy is IAB Tech Lab
  Content Taxonomy 3.1 (CC BY 3.0) minus `Events`, `Genres` and `Sensitive Topics`; `development/post-tags.md`.
  `PostLinkModel.SourceFields` exposes each link's latest native snapshot independently of merged mapped fields.
- `IFetchDestinationPolicy` optionally restricts a named source's initial and redirected page URLs before transport.
  Robots, host/network restrictions and refusal backoff still apply independently.
- `ILinkAvailabilityReader` optionally validates a known link's identity and source-specific unavailable markers.
  An inconclusive HTTP 200 becomes `Unrecognized` with no existence signal; ordinary HTTP-only sources keep their
  existing check behavior. Direct 404/410 and conditional 304 retain their transport evidence.
- Explicit schema.org Product nodes map to `PostKind.Listing`, listed prices, seller and place without event dates
  or ticket semantics; the common rule version is `rules@4`.

---

## Store

- PostgreSQL 16+, UTF-8, `pg_trgm`. `MigrateScfdOnStartupAsync` creates the database, refuses a non-UTF-8 one or one
  without `pg_trgm`, applies the migration set `scfd` (history `scfd_migration_history`, own advisory lock), and
  refuses a database whose `show_trgm('привет')` is empty. The set ran as `harvest` before; its first run moves that
  name's history tables to its own and keeps every row.
- Tables live in the schema `scfd` with plain names, beside a Form 1 consumer's own
  (`packages/Module/Migrations/migrations.md` § Schema); constraint and index names are plain too (`pk_runs`). The
  module keeps its own keyed Npgsql data source (`scfd`). `scfd.captures` is monthly-partitioned with a default partition;
  `scfd.ensure_capture_partitions(n)` creates months ahead.

---

## Runs, posts and pull delivery

- `IRunBroker`: `StartAsync`, `GetAsync`, `ListAsync`, `ListBySourceAsync`, `CancelAsync`, `SetPausedAsync`,
  `HostsAsync`, `SetReadingPaceAsync(sourceId, minDelayMs)` (1000–60000 ms on the source's host, returns its
  `SourceHealthModel`). Routes: `api/runs`, `GET api/sources/{id}/runs`, `api/runs/{id}/cancel`,
  `api/pipelines/{id}/pause`, `api/hosts?containerId`, `PUT api/sources/{id}/reading`.
- `ListAsync` (`GET api/runs?pipelineId&limit`) returns one pipeline's newest runs (default 50) and takes no `before`
  cursor: `ListBeforeAsync` and the `before` parameter were removed; a source's run history pages through
  `ListBySourceAsync`.
- `ListBySourceAsync` (`GET api/sources/{id}/runs`) pages a source's runs across its pipelines, newest queued first
  (the run id breaks a tie). Optional `pipelineId`, `needsAttention`, `from` and `to`, `pageToken` and `pageSize`
  (default 30, clamped to 1–100). `from` and `to` are ISO-8601 instants (UTC `Z` or an offset, URL-encoded) of the
  half-open range `[from, to)`, either end open when left out; a range keeps the runs whose `finished_at` falls in it —
  the column the summary's `days` bucket stage runs by, so `from` and `to` a UTC day apart list the runs a grid day
  counts, plus the day's capture, check and refresh runs, which belong to no stage — and so drops active runs. `from`
  not before `to` is 400 `Validation`. `SourceRunPage` carries `items`, `pageSize`, `nextPageToken` (absent on the last
  page), `totalCount` for the filters, the range included, and `counts` over the source's whole history (`all`,
  `needsAttention`, and per pipeline). A changed token is 400 `PageTokenInvalid`; a source the caller cannot read is
  404. `RunModel.needsAttention` is
  `RunAttention.Matches`: failed, interrupted, or partial for a reason other than `page_limit` / `item_limit`.
- `RunModel.trigger` (`scfd.runs.trigger`) names what queued a run: `manual` for `StartAsync` (a person's Post FollowUp Capture
  now), `schedule` when a schedule row fell due; `continuation`, `join`, `intake` and `link` are reserved. A reply from
  a service that predates the field reads as `manual`. The source overview's `lastPostFollowUpCapture` and each section's
  `lastRun` carry the same `trigger`.
- `IPostBroker`: `SaveCaptureAsync`, `ObserveLinkAsync`, `GetPostAsync`, `ListPostsAsync`, `MergeAsync`, `UnmergeAsync`.
  Routes: `api/posts`, operator-only `captures`/`observations`, `api/post-merges`.
- `IDeliveryBroker`: `SubscribeAsync`, `GetSubscriptionAsync`, `ListSubscriptionsAsync`, `PullAsync`, `SetSelectorAsync`,
  `SetStateAsync`. Routes: `api/subscriptions`, `api/subscriptions/{id}/events`, `api/subscriptions/{id}/selector`,
  `api/subscriptions/{id}/state`.
- `ISubscriptionPreviewBroker`: `PreviewAsync`. Route: `api/subscriptions/preview`.

- all successful routes use the same `{ data }` envelope, including `{ data: { data, next, hasMore } }` for pull pages
- queueing joins an active run of the same pipeline and work kind; only active, permitted pipelines queue work
- runs, posts and host queues read inside visible containers; tenant run/pause controls require their own private container
- subscription creation verifies the tenant and readable container; subscription reads and pulls require its owning tenant
- every subscriber is a tenant, so delivery judges and carries the tenant's copy of a pool post, as a tenant's post read
  does: without its links from sources that are not pool-shareable and the field sources that name them. This holds for
  channel and selector events (ingest, extraction, backfill, a selector change, an adopt) and the preview; a post with
  links and none left is withheld, an unmatch included, and no selector matches through a hidden link. A pool post
  without links (a merge's loser, whose links moved to the survivor) is withheld from a tenant's post read, list and by
  id, and its events (`post.merged` and any later lifecycle event) carry a stub: `id`, `containerId`, `state`,
  `revision`, `firstSeenAtUtc`, `lastChangedAtUtc` and `mergedInto`, a `base` with only its `schema` and its
  `extraction` versions, and no field source or link. A kept link's duplicate reference
  (`PostDuplicateModel.referenceSourceId`) to a hidden link is dropped, and so is a source post's in a tenant's read of a
  pool source's posts (`api/sources/{id}/posts` and its `query`); an event's `linkId` and `runId` are cleared when the
  triggering link is hidden, and a hidden link's own `link.state` reaches no tenant. A tenant's own container is never
  trimmed
- HTTP capture/observation/merge controls require operator scope; no tenant can ingest into or merge the shared pool
- a hash-identical capture creates no new capture or delivery revision; replayed negative observations count once per run
- 404/410 evidence follows the source's check policy; challenges and rate limits never establish disappearance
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
  in `scfd.post_extractions` with verbatim evidence for every date, price and rental term, and is not part of the
  post or its delivery events until the subject layer reads it, except that a done `extract-listing` answer reaches the
  subscriptions that hold the post as `post.extracted` (§ Listing delivery); `development/extraction.md`
- a post whose title and text come only from source sections that declare the tags they imply (OLX's rental catalogs, Joymee's and BirBir's apartment rentals)
  is tagged in code with the write, tier `Rules`, and queues no `post-tags` call: `development/post-tags.md`
- a done extraction answer queues the post's subject resolution in the same transaction when `Scfd:Subjects:Enabled`
  is set; resolution binds the post with a role (`announcement`, `update`, `report`, `mention`) to one event or listing
  in `scfd.subject_relations`, keeps edition history in `scfd.subject_occurrences`, flags a weak or ambiguous match
  instead of binding it, and never writes the post or a delivery event; § Subjects reads them;
  `development/subjects.md`
- delivery stores immutable revision snapshots; `wow2.event.v1` selects the event projection while retaining post identity and provenance
- a selector subscription follows tags and sources instead of one pipeline: § Subscription selectors
- a post the subscription holds whose newest revision fails its filter or section arrives once as `post.unmatched`
  (that revision's identity, number and payload); later failing revisions, a restore from gone included, are withheld,
  lifecycle events (`link.state`, `post.merged`, `post.unmerged`, `post.purged`) still arrive, and the next passing
  revision arrives as `post.changed`. An absent or throwing filter decides nothing and sends no `post.unmatched`
- pull cursors contain the subscription and `(transaction, row id)` position, and read only below PostgreSQL's snapshot horizon
- a transaction committed late therefore cannot be skipped by an identity-only cursor; an old cursor replays stable event IDs
- module and HTTP forms share `RunBrokerConformance` and `PostDeliveryBrokerConformance` with the consumer fakes

`AddScfdClient` registers the registry and `IScfdReadBroker`, which offers `GetAllSources` and `GetPostById`.
`Client.Runs.AddScfdRunClient`, `Client.Delivery.AddScfdDataClient` and
`Client.Sources.AddScfdSourceClient` add operational HTTP brokers under the same endpoint and credential.
The module's `Module.*` registration extensions likewise opt each capability in separately.

`AddScfdRealEstateClient` registers `IRealEstateSearchBroker` against the separate
[real-estate search host](../codebase/scfd.backend-services/packages/Module/Search/search.md). Each category
route requires `posts:read` and scopes search pages to that category, container and tenant.

---

## Subscription selectors

A selector subscription (`SubscriptionKind.Selector`) follows Layer 1 tags and sources over one container instead of one
pipeline, so a client configures what it needs as data: subject types, taxonomy domains, topics, timeframes and sources.
It keeps one event log and one cursor, and it keeps no pipeline alive. `SubscriptionSelector`, `SelectorRules` and the
pure `SubscriptionSelectorMatcher` live in `Abstractions/Delivery`; the module, the fake, the preview and the diff all
call that one matcher, so a selector means the same everywhere.

- One fixed boolean form: `subjectTypes ∧ (domains ∨ topics) ∧ ¬excludeDomains ∧ ¬excludeTopics ∧ ¬excludeTimeframes ∧
  sources`; each domain include carries an `except` list. It expresses AND, OR and NOT without a free expression tree.
- A selector subscription needs a `name` (`^[a-z0-9][a-z0-9-]{0,63}$`, unique per tenant among non-archived
  subscriptions); it refuses `filterKey` and `pipelineId`. Events binds an intake source to it as `selector:{name}`.
- Matching reads the delivered revision's own envelope: `Base.Tags` of tier `SmallModel` or `Rules` (`type:`, `domain:`,
  `topic:`, `timeframe:`), never `scfd.post_tags`, so the verdict judges exactly what the event carries. A `Rules` tag is
  a source section's implied tag (`section-implied@1`), so an OLX rental ad is judged by `subjectTypes: [listing]` at once.
- A selector subscription's first event for a post is `post.new`, whatever content write came first; lifecycle events
  of a post it has never seen are withheld.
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
  "sources": {
    "include": [ { "groupId": "…", "context": { "defaultKind": "trade-fair" } } ],  // exactly one of groupId | sourceId | pipelineId
    "exclude": [ { "sourceId": "…" } ]                                             // no context on exclude refs
  }
}
```

- A request: `SubscriptionDeclaration` with `selector` and `name` (`pipelineId` is now optional: a channel needs it, a
  selector refuses it); a change: `SelectorChange { selector, windowSinceUtc?, changedBy? }`.
- A subscription reads back `name`, `selector` and `selectorVersion` (from 1, raised by each change).

### Limits

`SelectorRules` holds them; every form applies them.

- `domains` ≤ 50; `except` ≤ 20 per domain, each strictly under its key; `topics` and `excludeTopics` ≤ 100 each;
  `excludeDomains` ≤ 50; `excludeTimeframes` ≤ 5; refs ≤ 200 per list; a ref's `context` ≤ 32 pairs (key 1-64 chars,
  value ≤ 512).
- Keys match `^[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*$`; topics match `^[a-z0-9]+(-[a-z0-9]+)*$`, at most 40
  characters (the Layer 1 slug form); timeframes are `upcoming`, `ongoing`, `past`, `evergreen` or `unsure`.
- `Normalize` trims, lowercases, drops duplicates and keeps order; a domain listed twice keeps its first place. Source
  ref contexts keep their keys and values as given.
- The module also refuses a domain key absent from the active taxonomy, and a ref whose id is not in the subscription's
  container.
- A change window defaults to 30 days, reaches back at most 365 days and judges at most 10,000 posts.

### Evaluation

`SubscriptionSelectorMatcher.Evaluate(selector, post facts, sections, schema, subscription context)` is pure and returns
a verdict (`match`, `noMatch`, `pending`), the clauses that decided it and the merged context. The first step that
decides ends it:

```text
input: selector, post facts (envelope, links [linkId, sourceId, groupId, url], primaryLinkId),
       sections (pipelineId → sourceId, PipelineScope), schema, subscription context
1  schema == "wow2.event.v1" and envelope.Kind != Event          → noMatch [no-schema]
2  ref matches link: group = link.groupId | source = link.sourceId
                     | section: section.sourceId = link.sourceId and section.scope.IncludesUrl(link.url)
   eligible = links where (include empty or some include ref matches) and no exclude ref matches
   eligible empty                                                → noMatch [no-source]
3  context link = primaryLinkId if eligible, else first eligible link (post.Links order)
   context = subscription context, then contexts of include refs matching the context link,
             group refs, then source refs, then section refs, each in list order; later keys win
4  no tag clause (subjectTypes, domains, topics, excludeDomains, excludeTopics, excludeTimeframes all empty) → match [sources]
5  small = envelope.Tags where Tier ∈ {SmallModel, Rules}; small empty → pending [untagged]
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

- Domain checks use the most specific tagged nodes: `PostTagsOverlay` adds every ancestor, so `domain:style-fashion`
  sits on each beauty post and `except` must see the leaf.
- Topic terms match whole hyphen tokens: `clothing` matches `designer-clothing`; `textile` does not match `textiles`.
  Plurals stay explicit.
- A post with no `SmallModel` or `Rules` tag, or no `type:` tag while `subjectTypes` is set, is **pending**: no event, no
  `post.unmatched`. The tags' own `post.changed` re-judges it.
- A `wow2.event.v1` selector needs `Base.Kind == Event`, else `noMatch` (`no-schema`).
- `excludeTimeframes` reads a `timeframe:` tag on the envelope; a post without one is never vetoed and never pending.
  The tag comes from the Layer 1 overlay when it writes one; until then the clause has no effect.
- Clauses: `type:{type}` · `domain:{key}` · `topic:{term}` · `sources` for a match; `except:{key}` ·
  `exclude-domain:{key}` · `exclude-topic:{term}` · `exclude-timeframe:{value}` · `no-type:{type}` · `no-source` ·
  `no-schema` · `no-subject` for a `noMatch`; `untagged` · `unsure-type` for a `pending`.

### Deliverability

`SubscriptionSelectorMatcher.Choose(type, verdict, seen, unmatched, stateChanged)` names the one event a write appends
to a selector subscription's log, or none. Content writes are `post.new`, `post.changed` and `post.extracted`; every
other type is a lifecycle write (`link.state`, `post.merged`, `post.unmerged`, `post.purged`, `post.relisted`).

| Seen by the subscription | Verdict | Write type | Appends |
|---|---|---|---|
| no | match | `post.new` · `post.changed` · `post.extracted` | `post.new` |
| no | any | lifecycle | nothing |
| no | noMatch · pending | any | nothing |
| yes | match | any | the write's own type |
| yes | any | lifecycle | the write's own type |
| yes, newest content record `post.unmatched` | noMatch · pending | content | nothing |
| yes | noMatch | content | `post.unmatched` (once) |
| yes | pending | content | the write's type only when the post's state changed, else nothing |

"Seen" and "newest content record" are read as `DeliveryEventWriter.AppendAsync` reads them (the lateral `previous` and
`revision` subqueries over the subscription's log).

### Event additions

- `DeliveryEvent.match` (`SubscriptionMatch`): `{ selectorVersion, verdict: match | noMatch | pending, clauses[] }`;
  omitted for channel subscriptions. It rides each event and is stored in `scfd.subscription_event.matched`
  (`{ selectorVersion, verdict, clauses, context }`); it is never written to the shared post, and the `wow2.event.v1`
  payload bytes stay as they were.
- Payload: for a selector event, after the schema's render, the top-level `context` is the stored `matched.context`, for
  any schema: each include ref's opaque `context` is the "defaults in the payload" (a channel's `defaultKind`), and it
  survives Events' backlog pass, which re-maps from the stored payload. Channel events render byte-identically.
- `DeliveryEvent.context` stays the subscription's own context.
- Item id: ingest and subscribe-backfill keep `sha256("{postId:N}:{revision}:{type}")`; a selector change and `adopt` use
  `sha256("{postId:N}:{revision}:{type}:s{selectorVersion}")`, so a second unmatch or re-match at the same revision is
  not swallowed by the item's unique index; a listing answer's `post.extracted` uses
  `sha256("{postId:N}:{revision}:post.extracted:ai{promptVersion}:{model}")` (§ Listing delivery).
- Reasons: `ingest` (writes), `backfill` (new matches from subscribe, a change or an adopt), `resync` (an unmatch or
  re-match from a change or an adopt).

### Subscribing, changing and stopping

- `SubscribeAsync` with a `selector`: `name` required and free (`Conflict` when a non-archived subscription of the tenant
  holds it); `pipelineId` and `filterKey` refused; the container is the pool or the tenant's own; the selector is
  normalized and validated (limits, taxonomy keys, refs inside the container). One selector subscription follows one
  container: sources are refs to a group, a source or a section (a pipeline's scope), judged per link; an empty include
  means the whole container, exclude wins. Backfill `Live` or `Since` appends `post.new` (reason `backfill`) for each
  match, under the container lock.
- `SetSelectorAsync`: only on a selector subscription, not archived. A selector equal to the stored one returns
  `Changed = false` and writes nothing. Otherwise the version rises, and one window re-judges on the same cursor: every
  post the subscription has any event of, plus live posts changed since `windowSinceUtc` (default 30 days, at most 365, at
  most 10,000 posts; a larger window is refused and nothing is written). A post held and no longer matching arrives as
  `post.unmatched` (reason `resync`), an unmatched post that matches again as `post.changed` (`resync`), a live post not
  held that now matches as `post.new` (`backfill`); a pending post is counted. Item ids carry `:s{version}`. Each version
  and its counts are kept in `scfd.subscription_selectors`, with `changedBy`.
- `SetStateAsync`: `active` ↔ `suspended`; any state → `archived`; `archived` → another state is a `Conflict`; the same
  state returns the subscription unchanged.
- After a subscribe or a change commits, the module calls each registered selector-change hook with the subscription and
  the window; a hook's failure is logged and never fails the write.

### Preview

`ISubscriptionPreviewBroker.PreviewAsync(request)` judges a selector, saved or not, over the tenant's copy of one
container's live posts (§ Runs, posts and pull delivery: no link of a pool source that is not pool-shareable) that
changed since `sinceUtc` (default 30 days, at most 365; at most 5,000 posts, `truncated` past it) and writes nothing.
Access is as for subscribing: an active tenant, and the pool or the tenant's own container, else `NotFound`.

- Counts by verdict (`matched`, `noMatch`, `pending`), `tagged` (posts with any `SmallModel` or `Rules` tag) and a row per source of
  each post's context link.
- Per clause: for each subject term (`domain:{key}`, `topic:{term}`) `adds` counts matched posts that stop matching when
  that term alone is removed; for each exclusion (`except:{key}`, `exclude-domain:{key}`, `exclude-topic:{term}`,
  `exclude-timeframe:{value}`, `type`) `removes` counts posts that match once it alone is removed (for `type`:
  `subjectTypes` cleared).
- `samples` (0-50): the newest matches, titles from `base.title` and `base.extras.postTags.titleEn`. `nearMisses`: up to
  10 newest `noMatch` posts that one relaxation of the selector admits, `clauses` naming that relaxation.

### Extraction demand and operations

- Demand: the `IPostExtractionDemand` a host opts into is `Scfd:Processing:Extraction:Wanted`, wanted in every
  container, united with the (subject type × domain include key) pairs of active selector subscriptions, each wanted only
  in the container its subscription follows (`PostExtractionWant.ContainerId`; `SelectorRules.Pairs`; an empty
  `subjectTypes` means event and listing). `except`, topics and exclusions add nothing: the extraction `want` has no topic field. A change
  invalidates the cached demand and, when extraction is on, backfills the changed window.
- `ISubscriptionOperationsBroker` (module; the `subscriptions` host verb calls it):
  - `DiffAsync`: current verdicts of a selector subscription against a registered filter over a window (default 7 days,
    at most 365, at most 10,000 posts); counts for both, each side only and pending, and the disagreeing posts with
    their clauses, subject type, domains, topics and timeframe. Stateless; writes nothing.
  - `ExplainAsync`: one post's current-revision verdict, clauses and merged context, and whether the subscription holds
    it (`none`, `held`, `unmatched`).
  - `AdoptAsync`: for a selector subscription of the same tenant and container, writes `post.unmatched` (`resync`) for
    posts that other subscriptions delivered and the selector rejects, and `post.new` (`backfill`) for matches it never
    held; a pending post is counted. Item ids carry `:s{version}`; `dryRun` writes nothing and a second run writes
    nothing.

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

`ISubjectsBroker` (`Subjects`) — the subjects posts are about and their change feed, read-only, inside one container
(build plan step D, scfd-entity-model #2 and #8). Resolution, merge and split are the module's `ISubjectBroker` and the
`subjects` host verb.

| Member | Returns | Failures |
|---|---|---|
| `SearchAsync(containerId, query?, subjectType?, domain?, limit = 20)` | `SubjectSummaryModel` best first (newest first without a query): type, name, aliases, primary domain, status, cadence, `score`, `years` (each `SubjectYearSummaryModel`: real occurrences, posts, `predicted`), the predicted next start, counts of occurrences, posts and sources | `NotFound` container · `Validation` query over 300, type, domain key, limit outside 1–100 |
| `GetAsync(containerId, subjectId)` | `SubjectTimelineModel`: the subject, `requestedId` when merged, posts and sources, `years` each with its `OccurrenceModel`s (label, starts, ends, precision, certainty, `predicted`, status, `place`) and posts | `NotFound` container or a subject the container does not hold |
| `ListPostsAsync(containerId, subjectId, year?, role?, limit = 50, cursor?)` | `CursorPage<SubjectPostModel>` newest posted first: post id, role, changes, occurrence, `year`, title, link, source id and name, posted at, first seen, bound at | as `GetAsync` · `Validation` year outside 1900–2200, role, limit outside 1–200, a cursor of another subject |
| `CalendarAsync(containerId, from, to, domain?, subjectType?)` | `SubjectCalendarEntryModel` earliest first: the event (id, type, name, domain, cadence), its `OccurrenceModel` and posts | `NotFound` container · `Validation` `to` before `from`, a window over 366 days, type, domain |
| `PullEventsAsync(containerId, cursor?, limit = 100, subjectType?, domain?)` | `CursorPage<SubjectEvent>`: event id, `SubjectEventTypes` type, when, the subject's id, type, name, domain, status and cadence, the occurrence after and `previous` before, `changes`, `relatedSubjectId`, `replacesOccurrenceId`, the post that caused it | `NotFound` container · `Validation` limit outside 1–500, a malformed cursor or one of another container |

- A post's `year` is its occurrence's start year, else its posted year, else its first-seen year; only surviving posts
  count. `SubjectQueryRules` holds the request rules every form applies; `SubjectErrors` the subject errors.
- The change feed is `scfd.subject_events`, appended in the changing transaction: `subject.created`, `subject.changed`,
  `subject.merged`, `subject.split`, `occurrence.added`, `occurrence.changed`, `occurrence.confirmed`,
  `occurrence.predicted`, `occurrence.removed`. Its cursor follows the pull rules: `(transaction, row id)` below the
  snapshot horizon, opaque and bound to its container; an older cursor replays, an empty page returns the cursor given.
- Subscription delivery does not read the feed; per-subscription routing of subject events is a later selector field.
- Routes: `GET api/subjects?containerId&q&type&domain&limit`, `GET api/subjects/{id}?containerId`,
  `GET api/subjects/{id}/posts?containerId&year&role&limit&cursor`, `GET api/subjects/calendar?containerId&from&to&domain&type`,
  `GET api/subjects/events?containerId&cursor&limit&type&domain` (`SubjectRouteConstants`); `{ data }` envelope.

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

`ISourceOverviewBroker` (`Sources`) — the console's Sources area, read-only over the registry, run, post and delivery
stores. Groups and display names are `IRegistrationBroker`'s; the reading pace is `IRunBroker`'s.

| Member | Returns | Failures |
|---|---|---|
| `ListOverviewAsync(containerId)` | one `SourceOverviewModel` per registered source, by name: operational `state`, persisted `sourceState`, `permission`, `lastPostFollowUpCapture` with its work `kind` and `lastSuccessfulPostFollowUpCapture` (both details runs only, below), `nextPostFollowUpCaptureAt`, `postCount`, `processedCount` (the source's non-merged posts with a tags answer of any status, equal to the unfiltered processed `total`), `newPostsDaily` (14 UTC days, today last), `sections` (one per pipeline), `health` | `NotFound` container |
| `GetSummaryAsync(sourceId)` | `SourceSummaryModel`, the Overview tab's one read: `sections` (those with an available stage, in the overview's order, each with its `stages`), `attention` (below) and `days` (below) | `NotFound` source |
| `ListSourcePostsAsync(sourceId, limit = 200)` | `SourcePostModel` newest first: title, kind, state, revision, first seen, last changed, the section that first captured it, stated start, URL, the first image's source URL (never a `fileRef`) | `NotFound` source · `Validation` limit outside 1–500 |
| `QuerySourcePostsAsync(sourceId, query)` | `SourcePostPage(items, nextCursor, matched, total, ignored, facets)` under the general filter set (below); each item carries `goneAt` | `NotFound` source · `Validation` limits, an unknown sort or a cursor of another query |
| `QuerySourceProcessedAsync(sourceId, query)` | `SourceProcessedPage(items, nextCursor, matched, total, ignored, facets)` under the general filter set (below), `type` naming the tags' subject type: every surviving post with a `post-tags` answer — the post's card fields (`kind`, `state`, `postedAt`, `language`, `pipelineId`, `imageUrl`, `goneAt`, read as the Posts list reads them), its `ProcessedTagsModel` (subject type, domains with labels, topics, about, timeframe, English title, flags), the extraction of its tagged type about the same content with an event or listing summary — each answer's `ProcessedAnswerModel` (provider, model, prompt version; cost, latency and input and output tokens from the inference log) | `NotFound` source · `Validation` limits, an unknown sort or a cursor of another query |
| `GetSourceProcessedPostAsync(sourceId, postId)` | `SourceProcessedPostDetailsModel` for one post the processed list shows: `post` (the list's `SourceProcessedPostModel`, with every tag and the unsure flags), `evidence` (the quotes the stored extraction answer keeps: `occurrences[i]` with its `certainty`, `prices[i]`, `registration.opens`/`.deadline` and `price` with their value, `rentalTerms.{term}` with value and status; none without a done extraction), `passes` (the `post-tags` pass, then the extraction's: `pass`, `status`, `error`, `inferenceId`, and the `ProcessedAnswerModel`) | `NotFound` source · `NotFound` post another source holds, one not tagged yet, or an unknown one (`SourceProcessedQueryRules.PostNotFound`) |
| `ListPostRevisionsAsync(containerId, postId)` | `PostRevisionModel` newest first: `revision`, `at`, `changed`; empty for a post from before `006` | `NotFound` post in the container |

- For an active source with open/granted permission, operational `state` is `needsAttention` while the host is paused,
  even with a run queued behind the pause; else `collecting` while a run is queued or running; else `needsAttention`
  when the host has failed 3 or more times in a row, the last collection or processing run failed, or a section stage
  needs attention as the summary judges it (`SourceSummaryRules.NeedsAttention`): the stage's `lastRun` failed — the
  `stageFailed` item; a cancelled or interrupted run and an `overdue` stage do not count; else `healthy` when a
  section has automatic work; else `idle`. The module reads every listed
  source's stage runs in one query, the summary's own. A master-paused source is
  `idle`; another unreadable source needs attention. `sourceState` and `permission` distinguish these causes without
  inferring enablement from operational health.
- A section's `collecting` requires a readable source, an active pipeline and an enabled, non-manual Capture,
  Post Preview Capture, Post FollowUp Capture or Post Content Processing schedule whose stage is not disabled. `nextDueAt` and `nextWorkKind` identify the
  earliest such due schedule.
- `lastPostFollowUpCapture` is the source's newest details run, a `capture` or a `postFollowUpCapture` (`SourceCollectionSelection.DetailsKinds`),
  whatever its outcome, and `lastPostFollowUpCapture.kind` says which; `lastSuccessfulPostFollowUpCapture` is the newest of them that completed
  or ended partial, even with 0 new posts. Only a details run covers the source's posts: a `postPreviewCapture` run pages
  through the listing without the details and a `postContentProcessing` run works on stored posts, so neither moves the two fields,
  while `state` still weighs them.
- `sections[].postFollowUpCaptureKind` selects the available manual action: enabled legacy Capture, then a configured,
  non-disabled Post FollowUp Capture, Post Preview Capture or Post Content Processing stage. Stage automation may be off while manual execution remains
  available. An unreadable source or inactive pipeline has no manual kind. Nullable kind fields are omitted on the
  wire. Older servers lacking `sourceState` cannot support the console's master source control; the client withholds
  those writes instead of treating an ignored `paused` field as a successful update.
- The post resolve writes `scfd.post_revisions` on create (`changed = {created}`) and on each revision rise, naming
  the top-level `base` fields that changed (never `extraction`, `fieldSources`, `flags`).
- The processed read picks the tags answer a post's own resolve picks (the done answer about its current title and text,
  else the newest done one, else the newest attempt) and the extraction about that answer's content; cost and latency
  are the answer's attempt as the AI module's inference log holds it, read by the post revision it answered, and absent
  when the log holds no row for it: every internal host composes the log's read side whatever
  `Scfd:Processing:Ai:Enabled` says, and only a public host keeps none; the fake keeps no log. It carries no post text
  beyond the title, and its summaries leave out the evidence quotes. The details read returns them (`evidence`): the
  answer stores a quote only behind a date, a price, a registration date and a rental term, so no other field has one;
  `inferenceId` is the stored `inference_id` of each answer, present with or without the inference log, absent in the
  fake.
- Summary (`GetSummaryAsync`, `SourceSummaryRules`, shared by every form):
  - A stage is available as `GET api/pipelines/{id}/stages` reports it (readable source, active pipeline, adapter
    steps, a discovery catalog for Post Preview Capture), less a stage turned off (`stage.disabled`). Stages keep the console order
    Post Preview Capture, Post FollowUp Capture, Post Content Processing; a run belongs to the stage of its own work kind (`PipelineStageKinds.StageOf`), so
    capture, check and refresh runs belong to none.
  - A stage's `mode` is `scheduled` when an enabled, non-manual, non-disabled row of its kind drives it, else
    `onDemand`. `every` is that row's interval (none on a cron) and `nextDueAt` its due time. `overdue` holds when
    `nextDueAt` lies more than one `every` in the past.
  - `lastRun` is the stage's newest finished run (completed, partial, failed, cancelled, interrupted); `activeRun` is
    its queued, running or paused run. `pending` and `failed` (Post FollowUp Capture only) are the stage list's counts of
    discoveries with `detail_state` `pending` (queued) and `failed` (parked included). A section's `name` is the
    pipeline's name, else its URL, else the source's name or handle.
  - `attention` holds only problems that need action, danger before warning, then newest `at` first (none last);
    ties keep sections first, in stage order, then the host and runs. A cancelled or interrupted run resolves itself
    and a late schedule shows in the console's header, so neither raises an item:
    - `stageFailed`: the stage's `lastRun` failed (danger); `at` is when it finished.
    - `backlog`: a Post FollowUp Capture stage has `pending` + `failed` > 0 and its `lastRun` is not completed or partial
      (warning); `count` is that sum.
    - `consecutiveFailures`: `health.consecutiveFailures` from 1 (warning) and from 3 (danger); `count` is the
      failures.
    - `hostPaused`: `health.pausedUntil` is in the future (warning); `reason` is the pause reason, and there is no `at`.
    - `refusal`: `health.lastRefusal` is newer than `lastSuccessfulPostFollowUpCapture.at`, or there is no successful Post FollowUp Capture
      (danger); `reason` is the fetch outcome (`challenge`).
    - `runsNeedAttention`: the source's runs of any kind that finished in the last 7 days and match
      `RunAttention.Matches` (warning); `count` is those runs, `at` the newest.
  - The worker being off is the console's own fact (`localWorkerEnabled`); the server adds no row for it.
  - `days`: UTC days of the last 371 (53 weeks), oldest first, that have a finished stage run or a new link. `runs`
    counts the stage runs by the day they finished, keyed by stage, a stage with none left out; `failed` counts those
    that failed; `newPosts` counts the source's links first seen that day (`scfd.post_links.first_seen_at`).
  - Module: the registry's source and pipelines, then four queries whatever the section count — each stage's last
    and active run, each section's pending and subscribers, the attention runs with the last successful Post FollowUp Capture, and
    the days. The overview's two health reads follow, and `031-run-finished-index` serves the finished-time ranges.
- Routes: `GET api/sources/overview?containerId`, `GET api/sources/{id}/summary`, `GET api/sources/{id}/posts?limit`,
  `POST api/sources/{id}/processed/query` (the Posts query's body, `SourceProcessedQuery`),
  `GET api/sources/{id}/processed/{postId}`,
  `GET api/posts/{id}/revisions` (`containerId` optional; without it the caller's visible containers are searched),
  and the registry's `GET`/`POST api/sources/groups`, `PUT api/sources/{id}`.

| Form | Implementation | Registration |
|---|---|---|
| 1 | `ModuleSourceOverviewBroker` (Module, `Sources/`) | `AddScfdSources()` |
| 2/3 | `ApiSourceOverviewBroker` (Client) | `AddScfdSourceClient()` after `AddScfdClient` |
| fake | `FakeSourceOverviewBroker` (Testing) over the registry, run, post and delivery fakes | constructed |
| fe | `createScfdClient` (`fe-scfd/kit`): `listSourceOverview`, `querySourcePosts`, `querySourceProcessed`, `getSourceProcessedPost` | the console's Sources pages |

- Conformance: `SourceOverviewBrokerConformance` runs against all three, seeding answers through `SeedAnswersAsync`
  (`ProcessedAnswerSeed`, its `Evidence` written into the answers' own shape for the module and client, kept as given in the fake: SQL rows for the module and client, `SeedAnswers` for the fake); groups, names and `maxPages` join
  `RegistrationBrokerConformance`, the reading pace `RunBrokerConformance`. The summary cases finish, refuse and
  schedule through store hooks (`FinishRunAsync`, `RefuseRunAsync`, `SetNextDueAsync`, `FailHostAsync`). The fake
  stands in the generic adapters' stages and seeds what it has no store for (`SeedPending`, `SeedHostFailures`).

### Stages, discoveries and Posts queries

Every route checks container access and returns 404 for an item the caller cannot see. Successful payloads use
the standard `data` envelope.

| Route | Access | Request and response |
|---|---|---|
| `GET /api/pipelines/{id}/stages` | `pipelines:read` and container read | `PipelineStageModel[]` with effective options, schedule, catalog when available, operation keys, recent runs and, for Post Content Processing, the registered processor keys with their console labels (`processorLabels`) |
| `PUT /api/pipelines/{id}/stages` | `pipelines:manage` and container write, as `PUT /api/pipelines/{id}` | A `ScheduleDeclaration` with stage options for Post Preview Capture, Post FollowUp Capture or Post Content Processing. Returns whether settings were saved |
| `GET /api/pipelines/{id}/discoveries` | `pipelines:read` and container read | Optional `state` (`pending`, `captured`, `failed`, `gone`), `offset` and `limit` (default 50, maximum 200). Returns `PipelineDiscoveryModel[]` |
| `GET /api/sources/{id}/runs` | `pipelines:read` and container read | Optional `pipelineId`, `needsAttention`, `pageToken` and `pageSize` (default 30, maximum 100). `SourceRunPage` returns runs newest queued first, `nextPageToken`, `totalCount` and the source's whole-history `counts` |
| `GET /api/runs/{id}/audit` | `pipelines:read` and the run's container read | Optional `offset`, `limit` (default 100, maximum 200) and `newestFirst`. Returns `RunAttemptModel[]` with outcomes, retry times, HTTP statuses and recorded operations |
| `POST /api/sources/{id}/posts/query` | `posts:read` and container read | `SourcePostQuery` `{search, filters: {key: [values]}, sort, limit, cursor}` plus an optional post ID; limit default 30, maximum 90. `SourcePostPage` returns `items`, `nextCursor`, `matched`, `total`, `ignored`, `facets` and page size bounds |
| `POST /api/sources/{id}/processed/query` | `posts:read` and container read | `SourceProcessedQuery`, the same body without the post ID. `SourceProcessedPage` returns `items`, `nextCursor`, `matched`, `total`, `ignored`, `facets` |

The general filter set (`SourcePostQuerySelection`, `SourceProcessedQuerySelection`) is one set for every source and
both tabs. Source- or domain-specific filters (rooms, price, event timing, extraction) belong to a product's thin
wrapper, not SCFD. No relevance filter exists: relevance is a subscriber's call from the tags (§ Source host).

- `search` (200 characters at most) finds text in the title (the link when untitled) or the post text, case-insensitively.
- `filters` maps a key to a list: values in one key are any-of, keys combine with AND; an empty list or a missing key
  is no filter. Keys (`SourcePostFilterKeys`): `type` (the post kind on Posts: `event`, `listing`, `offer`, `news`,
  `promo`, `discussion`, `other`; the tags' subject type on Processed, which adds `none` and `unsure`), `section` (the
  Post FollowUp Capture section, or the publisher category where the adapter declares `publisherCategory`), `language`,
  `availability` (`live`, or `gone` when every verifiable link is gone; a suspect post is `live`). An unknown key is
  ignored and echoed in `ignored`; an unknown value matches nothing. Never a failure.
- `sort` (`SourcePostSorts`), each newest first: `posted` (default) is the publisher's date, falling back to first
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
| GET | `/api/ocharo/sources/presets` | operator `tenants:manage` | original preset keys, names, seeds and authority |
| GET | `/api/ocharo/sources/registry` | operator `tenants:manage` | `{ format, reviewedOn, groups }`; a read neither provisions nor fetches |
| POST | `/api/ocharo/sources/setup` | operator `tenants:manage` | `{ tenantId, containerId, sources: [{ sourceKey, seed, groupId, channelId, eventFamily?, sourceId, pipelineId, subscriptionId }], selectorSubscriptionId?, selectorVersion? }` |

- The registry (`sources/Module/Ocharo/ocharo-event-sources.json`, [review](../research/ocharo-source-registry.md))
  lists each publisher, its channels and each channel's collection mode: `reader` (installed reader), `provider`
  (installed opt-in integration; credentials and publisher access required), `planned`, `manual`, `reference`. Rank
  measures relevance, not readiness; only owned channels with an installed collector can be provisioned.
- Setup takes `{ enableSchedules: false, includeInstagram: false, groupIds?: string[], selector: false, selectorReset: false }`;
  `selector` provisions the one `ocharo-events` selector subscription (`sources/Module/Ocharo/ocharo-selector.json`) and
  keeps a client's edits, `selectorReset` also writes the file's selector over it, and a reset without `selector` is refused. Without `groupIds` it keeps
  the original five website scopes and, when asked, the registry's default Instagram routes; explicit IDs select every eligible
  channel in those groups. An unknown group, or a group with no eligible channel, fails before any row is written.
  CAEx is selectable explicitly and has no link-check schedule. Instagram accounts have separate publisher sources
  and pipelines. Teplo Fest and Teplo Store belong to the Teplo Store group; their event-family metadata remains distinct.
- Setup creates missing identities and keeps existing rows, cadences and keys. New Ocharo website captures run on their profile's cron cadence (default 01:00, 07:00, 13:00 and 19:00
  Asia/Tashkent) when enabled; existing pipelines keep their rows, plus a daily link check for individual-link sources; Instagram schedules start disabled. Sources stay
  private to the tenant, non-pool-shareable, AI-disabled, robots-obeying and window-complete; differing existing
  AI/sharing/robots settings need operator review. The host verb `ocharo setup|status`:
  `engineering/deployment/deployment.md` § Provisioning Ocharo on a target.
- Subscriptions request `wow2.event.v1` with filter `ocharo-fashion-v1` and context `catalog=ocharo-fashion`,
  `sourceGroup`, `sourceChannel` and optional `eventFamily`. Existing subscriptions keep their IDs and context; the
  setup response maps them to groups. Each observed event keeps its own source link; groups never auto-merge editions.
- `ocharo setup --selector [--selector-reset]` (and `selector` / `selectorReset` on the setup route) ensures the tenant's one
  selector subscription `ocharo-events` from the shipped selector file over the container's groups: created when absent,
  kept as is when present (a client's edits survive), reset to the file only with `--selector-reset`; the response adds
  `selectorSubscriptionId` and `selectorVersion`. § Subscription selectors.
- `media` `[{ kind, url, fileRef, hash, width, height, role }]` lists the post's media with the source `url`, the credit link
  every consumer shows. `fileRef` is the Files file id (GUID, `D` form) of SCFD's copy of an `image`, filled when a page is
  pulled from the source-asset copy, and `null` for an image not copied yet and for any other kind (additive; golden
  `13-image-copied.json`). A copy made after an event was pulled arrives with the post's next event.
- The event payload keeps canonical source provenance in `links` and registration/ticket/other URLs in
  `contentLinks`. Dates keep their precision and evidence. `starts` and `ends` are `{ value, precision, certainty }`;
  `certainty` is `stated` for a date the post states and `estimated` for one the extraction pass estimated from an
  undated post (S17, `../development/extraction.md` § Estimated dates; additive). A stated date always replaces an
  estimate. An application deadline a reader states travels in the
  top-level `deadlines` list (additive to `wow2.event.v1`; `[]` when none is stated):
  `{ kind: "application", value, precision, raw, status: open | closed | unknown }`, copied from
  `schemaOrg.craftfair.applicationDeadline` (status from its badge), `schemaOrg.uzexpocentre.applicationDeadline` and
  `schemaOrg.afisha.applicationDeadlineEvidence.date`. The namespaces stay as recorded, with participation evidence;
  missing eligibility, fees or routes are unknown. Afisha/ANONS articles without an event announcement stay raw posts
  outside this stream.
- No relevance verdict (decided 2026-11-30): neither `wow2.post.v1` nor `wow2.event.v1` carries `classification`, and
  no read or filter key exposes one. Whether a post is relevant depends on the tags and filters each subscriber uses and
  changes with them, so it is the subscriber's call (`../development/post-tags.md` § No relevance verdict); migration
  `037-drop-post-verdict` removed the stored ones.
- The top-level `kind` is the event kind: the `format` of a done `extract-event` answer about the post's tagged title and
  text (`runway`, `trade-fair`, `exhibition`, …), null without one or when the answer was unsure. Its home is the
  envelope's own `PostEnvelope.EventKind` (`eventKind` on `wow2.post.v1`, omitted when null), which the extraction
  overlay writes on every resolve; it used to ride as `classification.kind`, which also fell back to the tags' subject
  type, so a tags-only revision now reads `kind: null` where it read `event` (golden `11`, `12`). The wire name and
  place of `kind` are unchanged; Events maps an unknown or null kind to its own default.
- Filter `ocharo-relevance-v1` passes what `ocharo-fashion-v1` passes plus a post the model tagged `type:event` and
  `domain:style-fashion`, both tier `SmallModel` with a score of 0.5 or above: the posts the retired verdict passed for
  Ocharo's pair. The key stays, since stored subscriptions name it; no subscription uses it until the selector (S09).
- `titles` `[{ text, language: "en", machine: true }]` follows `title` (additive to `wow2.event.v1`): SCFD's English title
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
| POST | `/api/processing/reruns` | `harvest:manage-storage`: `containers:manage` held by the operator | `PostRerunModel`: `202` with `runId` and its status route, or `200` for `dryRun`; queued, skipped and refused counts and a cost estimate per use case |
| GET | `/api/processing/reruns/{runId}` | the same | `PostRerunStatusModel`: the counts it queued with and, per work kind, the rows still waiting, running or retrying |
| POST | `/api/processing/eval-sets` | the same | `PostEvalSetModel`: a seeded sample of stored posts added to an AI eval set |
| any | `/api/ai/*` (`MapAiApi`) | `harvest:operator`: a live SCFD operator, and each route's own `ai.*` scope, which an operator holds | the AI module's use cases, prompts, labels, prices, runs, inference log, eval sets, eval runs and reports |

- A tenant key reaches none of them (`403`); without shared AI, `api/ai` is not mapped (`404`) and the processing
  routes refuse (`409`).

### Marketplace sources

- `AddScfdListingSources` composes the OLX, Domtut new-build and Joymee readers, the `marketplace-listing-v1` delivery filter
  and marketplace setup and imports. Listing posts skip the fashion-event filter. The filter passes a listing and asks to go
  without tag-only revisions: a `post.changed` whose revision differs from the one the subscription last received only in
  `tags`, `eventKind`, `extras.postTags` and `extras.listingAi` is not delivered (a model's tags, a backfill's rule tags);
  a changed title, text, price, date, media or state still is (`IDeliveryPostFilter.IgnoresTagOnlyChange`).
- A marketplace profile (`MarketplaceProfiles`) names a consumer's tenant, private container, saved searches, cadence,
  run budget and key name. Setup applies it idempotently, like Ocharo's, through the `marketplace setup|status` verb
  and operator routes (`internal` only):

| Method | Route | Policy | Result |
|---|---|---|---|
| GET | `/api/marketplace/profiles` | operator `tenants:manage` | the reviewed profiles; a read neither provisions nor fetches |
| POST | `/api/marketplace/{profile}/setup` | operator `tenants:manage` | `{ profile, tenantId, containerId, searches: [{ key, url, sourceId, pipelineId, subscriptionId }], consumerKey? }` |
| GET | `/api/marketplace/{profile}/status` | operator `tenants:manage` | each search's pipeline with its schedules, its subscription and the active key count |
| POST | `/api/marketplace/{profile}/searches/{search}/listings` | operator `tenants:manage` | imports one authorized rental into its tenant's subscription |

- Setup takes `{ enableSchedules: false, issueKey: false, rotateKey: false, allowAi: false, modelProcessing: null }`;
  `modelProcessing` `off` · `manual` · `auto` sets that mode on every collected source of the profile (new sources register
  with it, existing ones are updated, import-only sources stay `off`), as `ocharo setup` does, and without it a source keeps
  its mode, a new one registering `off`. `allowAi` alone is the older form: it opens a closed collected source to `auto` and
  never changes a `manual` or `auto` one; with `modelProcessing` it is refused unless that is `auto`. The mode decides what
  the AI passes do with Haven's ads (§ Listing delivery). One
  pipeline and one `wow2.post.v1` subscription per search, context `catalog` and `search`. The consumer's tenant key holds `events:read` only;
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
  Setup registers the public site source with open permission; the BirBir collection profile uses
  the open source path. [BirBir reader](../codebase/scfd.backend-services/sources/BirBir/birbir.md)
- Haven's `birbir-apartments-rent` and `domtut-apartments-rent` searches are restricted to imports. Setup reports
  `importOnly: true` and creates no schedules for them. Import requests carry `externalId`, `url` and `title`;
  `description`, `priceText`, `city`, `district`, `sellerName`, `publishedAt`, `attributes` and `imageUrls` are optional.
  Use content supplied or licensed for the private Haven tenant. A repeat with identical content reuses its capture.
- `joymee-apartments-rent` reads the public Joymee JSON catalog and confirms the listing is an active Tashkent
  apartment for long-term rent on each detail response. Delivery carries the public website URL in `joymee.ad.v1`.
  Joymee captures run on an interval when enabled. Link availability checks are disabled for this reader.

### Listing delivery

A done `extract-listing` answer reaches a product inside the subscriptions it already reads, as `post.extracted` with the
answer in `base.extras.listingAi`. Haven's key keeps `events:read`: the answer needs no new route, scope or key. Only a done
listing answer delivers: a failed or unavailable one, an `extract-event` one, and one about a title and text the post has
since changed raise nothing.

- **The event.** `type` `post.extracted`, `postId`, `reason` `ingest`, `revision` the post's own at the time (an answer adds no
  revision), and `data` the post's snapshot as `post.new` carries it (`wow2.post.v1`: `base`, `links` with `captureId`,
  `externalKey` and `sourceFields`) with `base.extras.listingAi` added. The stored post and its `post.new` and
  `post.changed` snapshots never hold the answer.
- **Who gets it.** A channel subscription, a marketplace search's `marketplace-listing-v1` one included, that already holds
  the post (an earlier `post.new`, `post.changed` or `post.extracted` of it) and whose section and filter the post still passes.
  A failing or absent filter sends nothing, so an answer never raises `post.unmatched`. A selector subscription judges the
  snapshot as any content write (§ Deliverability). A sibling search, or a subscription that never held the post, gets
  nothing: an apartment's answer does not reach the houses search. A subscription with no filter receives `post.extracted`
  like every other event type, as long as it already holds the post.
- **`extras.listingAi`.** Seven keys, none about contacts: the prompt never saw a phone, the answer has no field for a name or
  contact, and a contact the model invents is removed with a flag.

| Key | Holds |
|---|---|
| `schema` | `extract-listing@2`, the answer's code schema (`development/extraction.md` § Answers); a later shape changes the number |
| `promptVersion` | the prompt version that answered |
| `model` | `{provider}/{model}` that answered |
| `costMicroUsd` | the answering run's cost in millionths of a dollar, `0` for an answer from the cache; the AI inference log is the record |
| `revision` | the post revision the answer read: the captured revision it answered |
| `answer` | the checked `extract-listing@2` answer: offer, price with period, unit, location, author kind, `rentalTerms` with their quotes, and the rest of the schema |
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
      "kind": "listing",
      "title": "2 xonali kvartira",
      "tags": [
        { "tag": "type:listing", "tier": "rules", "version": "section-implied@1" },
        { "tag": "domain:real-estate/apartments", "tier": "rules", "version": "section-implied@1" },
        { "tag": "domain:real-estate", "tier": "rules", "version": "section-implied@1" }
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
            "propertyKind": "apartment", "offerType": "rent",
            "price": { "amount": 500, "currency": "usd", "period": "month", "negotiable": false, "evidence": "Narxi 500 USD oyiga" },
            "item": { "rooms": 2, "…": "…" },
            "rentalTerms": { "deposit": { "status": "present", "claims": [{ "evidence": "Depozit: 500 USD", "value": { "amount": 500, "currency": "usd" } }] }, "…": "…" },
            "author": { "kind": "owner" },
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

- **Ordering.** A subscription's log orders by commit. `post.new` is written with the capture, so it always precedes the
  answer, which a worker stores later. Section-implied tags are part of that same write: an OLX ad's `post.new` already
  carries them, and no tag-only `post.changed` follows. A `post.changed` for a new title or text can come before or after the
  answer about the older text: the answer describes the text of its own `listingAi.revision`, and when the new text is
  extracted a further `post.extracted` follows with the higher `revision`. A revision that only moved the tags raises no
  `post.changed` for a `marketplace-listing-v1` subscription, whatever wrote them: a model-tagged source of the profile, or a
  `post-tags backfill` giving an OLX ad stored earlier its rule tags, raises the post's revision but nothing is delivered to Haven.
- **Idempotency.** Delivery is at least once. The item id of an answer is
  `sha256("{postId:N}:{revision}:post.extracted:ai{promptVersion}:{model}")`: one event per post revision, prompt version and
  model, so a replay of the same answer writes nothing, and a re-run by another prompt version or model (a stronger model
  re-running a flagged answer) arrives as a second `post.extracted` at the same revision. A consumer dedupes by `itemId` and
  applies an answer by `(postId, listingAi.revision)`, the newest event winning; applying one twice changes nothing.
- **When it runs.** Per source mode (`development/extraction.md` § When it runs): `auto` queues extraction on the write,
  `manual` only a named run, `off` never. The demand must want the pair: Haven's `listing` + `real-estate`.

---

## Wire

- Enums travel as camelCase labels (`ownFetch`, `pendingApproval`); durations as ISO 8601 (`PT1H`); nulls are omitted.
- Dictionary keys are camelCased on write (`JsonOptionsConstants.Default`): step keys are lowercase by rule, but any
  consumer-supplied dictionary (a subscription's `context`) loses a leading capital.
