# Delivery/

`IDeliveryBroker` registers a tenant's channel or selector subscription and reads its durable event log.
`AddScfdDelivery()` registers the PostgreSQL implementation. Webhook delivery remains outside v0.1.

| Implements (Abstractions) | How |
|---|---|
| `Delivery.SubscriptionModel` · `DeliveryEvent` · `Enums.DeliveryEventType` · `CursorPage<T>`, and the subscription broker this lane declares | one durable log per subscription in `scfd.subscription_event`; the pull cursor reads `(tx, id)` below `pg_snapshot_xmin(pg_current_snapshot())` |

- Owns: `scfd.subscriptions`, `scfd.subscription_event`, `scfd.subscription_selectors`, `scfd.post_link_pipelines`.
- Rules: rows hold references and the immutable post revision snapshot, payloads render at read time; at least once;
  `event_id` stable across retries; `item_id` stable across subscriptions; webhook push waits on the core durable
  dispatcher, pull ships first.
- a channel subscription reads the posts its pipeline found (§ Which pipeline found a post), judged and received as
  stored; its section and filter then decide. A selector subscription reads the whole pool. An event names the triggering
  link and run as the write gave them
- `DeliveryEventWriter.AppendOneAsync` is the one insert every delivery write reaches (ingest, extraction, backfill,
  selector change, adopt): a repeat of the same item and type writes nothing, and a post whose every link is a source the
  instance turned off in its source catalog gets nothing, an unmatch included. The payload is written as given and a selector
  event stores its verdict json in `matched`. An item suffix such as `:s2`, a selector version, joins the item hash input, so
  a second unmatch or re-match at one revision stays a distinct item. `AppendRangeAsync` writes a chunk in one round
  trip, each event through that statement with its own gate and conflict rule, one after another, so the rows get their log
  ids in the order given; subscribe, a selector change and an adoption all write through it
- a subscription can access the shared pool or its tenant's own container; its pipeline must belong to that container
- a tenant holds one channel subscription per pipeline, schema, filter and context, among those not archived: an equal one is
  refused with `Conflict`, so a subscribe sent again after a lost answer delivers nothing twice. Two equal ones serve nobody,
  since a pull cursor is the reader's own and one log serves any number of readers. A different filter, schema or context
  is its own subscription; the backfill is no part of the comparison
- live/since backfill and capture writes share the container transaction lock, so joining cannot miss a racing write
- hosts register `IDeliveryPostFilter` implementations; nullable `FilterKey` selects one independently of opaque
  `Context`. Null accepts all posts; unknown keys fail subscription validation
- capture and backfill snapshots apply the filter; absent or throwing filters withhold new snapshots while raw
  posts and captures remain available. Stored filter keys survive restarts. A throwing filter's warning (key and
  exception) logs at most once per key per minute across every owner, since the owners are scoped
- known posts retain lifecycle events after a filter stops matching; new post identities always require a match
- a write that brings a post back (a check or a capture that finds it again, a merge with a live post, an undone merge)
  sends `post.new` to a matching subscription that never saw the post. The post's status before and after the write says
  whether it came back (`ChannelDeliveryRules.IsReturning`), never the status of the link that was written; the merged
  post an undone merge gives back counts as gone before it. A check, a merge or an unmerge of a post that stays live
  tells such a subscription nothing. A gone or
  merged post is announced to nobody new, whatever is written to it; a suspect one only by a content write.
  `ChannelDeliveryRules.Choose` and `SubscriptionSelectorMatcher.Choose` hold the two rules, shared with the fake
- a known post's first revision that fails its filter or section goes out as `post.unmatched`; later failing
  revisions, a `post.changed` that restores a gone post included, wait until one passes and goes out as its own type
  (`ChannelDeliveryRules.Choose`). An absent or throwing filter decides nothing: no `post.unmatched`, and
  rollup-state changes of a post not yet unmatched still go out
- a pull cursor binds its subscription and reads `(tx, id)` below `pg_snapshot_xmin(pg_current_snapshot())`;
  transactions that commit late cannot be skipped, and long-running transactions can delay visibility
- an empty poll preserves its cursor; an older cursor replays the same event identifiers and revision snapshots
- `wod.event.v1` subscriptions project the stored event mapping with post identity, revision, `status`, links, field
  provenance and `capture` (the newest captured link's id, time and URL); a subscription without that schema reads the
  complete post snapshot
- `media[].fileRef` of a `wod.event.v1` payload is the Files file id (GUID, `D` form) of the copy SCFD holds for that image,
  filled when a page is pulled (`DeliveryMediaFiles`) from `scfd.source_assets` through the sources the post is linked
  from; the source `url` stays beside it as the credit link, and an image with no copy yet keeps `null`. A copy made after
  an event was pulled reaches the subscriber with the post's next event
- every pulled event names its subscription's `pipelineId`; tag, keyword and selector subscriptions leave it null
- a stored event projection that carries the `mapping` stamp renders again through the current `EventSchemaMapper`, so
  every revision reads with camelCase string enums; a reader's own projection, without the stamp, is sent as stored
- a filter whose `IDeliveryPostFilter.ShouldIgnoreTagOnlyUpdate` is true (`marketplace-listing-v1`) goes without the `post.changed` of a
  revision that differs from the subscription's newest received snapshot only in `tags`, `formatType`, `extras.postTags`
  and `extras.listingAi` (`ChannelDeliveryRules.IsTagOnlyUpdate`): whatever wrote the tags, the post's revision rises and nothing is delivered. A
  changed title, text, price, date, media or state still is; selector subscriptions and other filters are untouched
- a done `extract-listing` answer is delivered as `post.extracted` (`DeliveryEventWriter.AppendExtractedAsync`), written by the
  Posts lane in the answer's transaction: to each active channel subscription that already holds the post (an earlier
  `post.new`, `post.changed` or `post.extracted`), inside its section and passing its filter, and to a selector subscription
  that follows it, with `extras.listingAi` on the delivered post (`contract.md` § Listing delivery). The item id adds
  `:ai{promptVersion}:{model}`, so a replay of the same answer is a no-op and another prompt version or model is its own
  event; the reason is `ingest`. A subscription that gets a stored post for the first time in a write receives the stored
  answer about its current title and text after it (`AppendStoredAnswerAsync`). When that answer read an earlier revision its
  item id also adds `:r{revision}`, so the next answer about the present one is not taken for a repeat. The stored post never holds the extras, and no revision is raised. An absent, throwing or failing
  filter sends nothing, so an answer never raises `post.unmatched`; a selector judges the snapshot as it judges any content
  write (`AppendSelectorsAsync`), and both judge and receive the copy their tenant may see, as `AppendAsync` does
- `ApiDeliveryBroker` and `ApiPostBroker` share `AddScfdDataClient()`; `PostDeliveryBrokerConformance` runs the same
  contract cases against the module, HTTP client and in-memory consumer fakes

### Which pipeline found a post

Several pipelines may read one source (Haven's three OLX searches, Afisha's two channels), so a link's source does not say
whose post it is. `scfd.post_link_pipelines` holds one row per link and pipeline that found it; `PostgresLinkPipelineRepository`
is its only SQL, and every write holds the posts lock. A row locks its pipeline's row, so a write to several pipelines
goes in the order of their ids.

| Writer | Records |
|---|---|
| `ModulePostBroker.SaveCaptureAsync` with a run | the run's pipeline, when the run finds links: capture, preview, follow-up, sweep, link or intake |
| the same without a run (operator import) | every pipeline of the source with `is_imported`, only while no run has found the link |
| `NewPipelines.SaveAsync`: `DeclarePipelineAsync`, the plan sync and the section staging | the new pipeline with `is_imported`, for every link of its source that was imported and no run has found |
| `LinkSightingWriter.RecordListedAsync`, on each completed results page | the run's pipeline for every listed link the store already holds, whether the run then reads its page or not |
| `LinkSightingWriter.RecordDetailAsync`, on each captured discovery | every pipeline whose results page listed that discovery before it was captured |

- `is_imported` marks a row no run stands behind. A run that finds the link clears it on its own pipeline's row; from then on
  neither an import nor a pipeline declared later adds a row, and the pipelines that owned the link by the import keep it.
  A link without rows whose capture names a run was found by a pipeline nobody recorded, so no new pipeline takes it.
- A check, a refresh, a metrics pass, an availability observation and a tags or listing answer find nothing: they read
  known links of the whole source. They deliver to the subscriptions that hold the post or whose pipeline found one of
  its links.
- A post is in reach of a pipeline when any of its links that is not retired is. A merge and an unmerge move links, and
  their rows go along; a subscription that holds a post keeps receiving it after its links part.
- `DeliveryEventWriter.AppendFoundAsync` announces a stored post to the pipelines that just found it: `post.new`, reason
  `ingest`, for a live or suspect post their subscriptions never saw, then the post's stored listing answer. A capture that also changes the post does the same
  through `AppendAsync`, so each subscription gets one event of the write.
- The section still decides after the membership: `HasUrl` of the pipeline's scope holds for at least one live link of the
  post, whoever found that link (`DeliveryEventWriter.IsWithinSection`, for a live write and a backfill alike).
- Migration 093 filled the stored links from captures, discoveries and checks. A pipeline that found a link and left none of
  these has no row until its next run finds the link; its subscribers keep every post they hold, and a new subscriber
  gets the post then.

### Selector subscriptions

A selector subscription (`kind='selector'`, with `name`, `selector jsonb` and `selector_version`, migration
`018-subscription-selectors`) follows Layer 1 tags and sources over one container instead of one pipeline.
`PostgresSelectorRepository` reads and writes what it needs; the rules live in `engineering/architecture/contract.md` § Subscription
selectors.

- Every write: `DeliveryEventWriter.AppendAsync` runs the channel loop, then judges the revision against each active
  selector subscription of the container with `SubscriptionSelectorMatcher.Evaluate` and `Choose`, so a write reaches a
  selector whatever run caused it. The verdict, the selector version, the clauses and the merged ref context are stored in
  `scfd.subscription_event.matched`; a pending post (no tags yet) writes nothing until the tags' own `post.changed`.
- Subscribe: a declaration with `selector` needs a free `name` (unique per tenant among non-archived subscriptions) and
  refuses `pipelineId` and `filterKey`; the selector is normalized, then validated by `PostgresSelectorRepository.ValidateAsync`
  (`SelectorRules.Validate`, then every domain, `except` and `excludeDomains` key an active taxonomy node, and every ref
  a group, source or pipeline of the container). Backfill `Live` or `Since` appends `post.new` (`backfill`) for each live or
  suspect match under the container lock, and version 1 enters `scfd.subscription_selectors`.
- Change: `SetSelectorAsync` writes nothing for an equal selector, and otherwise raises the version and re-judges one
  window on the same cursor: every post the log has an event of, plus live and suspect posts it has none of, changed since
  the window (30 days by default, at most 365 days and 10,000 such posts, else refused whole). Its item ids carry
  `:s{version}`, and the version row keeps the window, the counts and `updated_by`. The window read takes one row over its
  limit, so a caller sees it was exceeded.
- Change and adopt judge with `SelectorJudge` before they take the container lock, 200 posts a round trip. Under the lock
  they read the window again, judge only the posts that are new to it or have another revision, and write in chunks of 200:
  the lock covers the write, never the judging. The write stays under the lock because a log orders by transaction.
- State: `SetStateAsync` swaps `active` and `suspended`, takes any state to `archived`, and refuses a way out of
  `archived`; only an active subscription receives writes, and an archived one frees its name.
- Read: `PullAsync` renders `DeliveryEvent.Match` from `matched` and sets the payload's top-level `context` to its stored
  context, after the schema's render; a registered `ISelectorUpdateHook` runs after each committed subscribe or change
  with the subscription and the window, and a hook that throws is logged and ignored: a hook sees the stored selector and
  keeps its own state when it must retry.
