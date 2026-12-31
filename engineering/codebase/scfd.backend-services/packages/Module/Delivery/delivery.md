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
- `PostgresSubscriptionRepository.AppendEventAsync` is the one insert every delivery write reaches (ingest, extraction,
  backfill, selector change, adopt): a repeat of the same item and type writes nothing, and a post whose every link is a source the
  instance turned off in its source catalog gets nothing, an unmatch included. The payload is written as given and a selector
  event stores its verdict json in `matched`. An item suffix such as `:s2`, a selector version, joins the item hash input, so
  a second unmatch or re-match at one revision stays a distinct item; a verdict a pipeline's find turned carries
  `:f{linkId}:{pipelineId}`, a pair that is new once. `AppendEventRangeAsync` writes a chunk in one round trip, each event
  through that statement with its own gate and conflict rule, one after another, so the rows get their log ids in the order
  given; a selector change and an adoption write through it. A subscribe writes its backfill in one statement instead
  (`PostgresBackfillRepository`), with the same gate
- every subscription reads the one shared pool; a channel subscription's pipeline must exist
- a tenant holds one channel subscription per pipeline, schema, filter and context, among those not archived: an equal one is
  refused with `Conflict`, so a subscribe sent again after a lost answer delivers nothing twice. Two equal ones serve nobody,
  since a pull cursor is the reader's own and one log serves any number of readers. A different filter, schema or context
  is its own subscription; the backfill is no part of the comparison
- live/since backfill and capture writes share the posts lock, so joining cannot miss a racing write. A
  subscribe reads, judges and renders the pool before the lock (`ChannelJudge`, `SelectorJudge`) and keeps the events in a
  temporary table of its session; under the lock it judges only the posts that changed or were found meanwhile and copies
  the events into the log, so a capture waits under a second for a backfill of 20,000 posts
- `LockPostsAsync` waits without a command timeout, so a post write behind a long one is late and not lost; the caller's
  cancellation ends the wait
- hosts register `IDeliveryPostFilter` implementations; nullable `FilterKey` selects one independently of opaque
  `Context`. Null accepts all posts; unknown keys fail subscription validation
- capture and backfill snapshots apply the filter; absent or throwing filters withhold new snapshots while raw
  posts and captures remain available. Stored filter keys survive restarts. A throwing filter's warning (key and
  exception type) logs at most once per key per minute across every owner, since the owners are scoped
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
- a check or an undone merge can change what a post says: a gone link had supplied the text, or links left with the other
  post. `DeliveryEventWriter.AppendVerdictsAsync` then judges the post once more as a content change, after the lifecycle
  event and at the same revision, for channels and selectors alike. It sends only a new verdict
  (`ChannelDeliveryRules.IsVerdictNew`): a holder's log says how it last judged the post, and for a subscription that never
  saw the post the verdict on the post before the write decides. A post an undone merge gives back has no verdict before it,
  so a selector that changed during the merge gets it too. A merged post is judged by nobody until it comes back
- a suspended subscription receives nothing, and nothing written meanwhile is replayed when it turns active: a post that
  went gone or was edited in between stays as its log last said until the post's next write, and one first found in between
  reaches it only by a later write or, for a selector, by a selector change. A reader that must miss nothing keeps its
  subscription active and stops pulling instead; its cursor waits
- a post whose checked link is gone stays gone when a source without checks lists it (`Posts/posts.md`), so its new
  finder's subscribers get nothing until a link with checks returns
- a pull cursor binds its subscription and reads `(tx, id)` below `pg_snapshot_xmin(pg_current_snapshot())`;
  transactions that commit late cannot be skipped, and long-running transactions can delay visibility
- an empty poll preserves its cursor; an older cursor replays the same event identifiers and revision snapshots
- a pull marks how far the log was read (§ How far a log was read)
- `wod.event.v1` subscriptions project the stored event mapping with post identity, revision, `status`, links, field
  provenance and `capture` (the newest captured link's id, time and URL); a subscription without that schema reads the
  complete post snapshot
- `media[].fileRef` of a `wod.event.v1` payload is the Files file id (GUID, `D` form) of the copy SCFD holds for that image,
  filled when a page is pulled (`DeliveryMediaFiles`) from `scfd.source_assets` through the sources the post is linked
  from; the source `url` stays beside it as the credit link, and an image with no copy yet keeps `null`. A copy made after
  an event was pulled reaches the subscriber with the post's next event. Only a host with the worker of `../Media/media.md` copies
- every pulled event names its subscription's `pipelineId`; tag, keyword and selector subscriptions leave it null
- a stored event projection that carries the `mapping` stamp renders again through the current `EventSchemaMapper`, so
  every revision reads with camelCase string enums; a reader's own projection, without the stamp, is sent as stored
- a filter whose `IDeliveryPostFilter.ShouldIgnoreTagOnlyUpdate` is true (`marketplace-listing-v1`) goes without the `post.changed` of a
  revision that differs from the subscription's newest received snapshot only in `tags`, `formatType`, `extras.postTags`
  and `extras.listingAi` (`ChannelDeliveryRules.IsTagOnlyUpdate`): whatever wrote the tags, the post's revision rises and nothing is delivered. A
  changed title, text, price, date, media or state still is, and so is another set of links: a merge that only adds links
  reaches every holder as one `post.changed`. Selector subscriptions and other filters are untouched
- a done `extract-listing` answer is delivered as `post.extracted` (`DeliveryEventWriter.AppendExtractedAsync`), written by the
  Posts lane in the answer's transaction: to each active channel subscription that holds the post (its newest content event
  of it is not `post.unmatched`), inside its section and passing its filter, and to a selector subscription
  that follows it, with `extras.listingAi` on the delivered post (`contract.md` § Listing delivery). The item id adds
  `:ai{promptVersion}:{model}`, so a replay of the same answer is a no-op and another prompt version or model is its own
  event; the reason is `ingest`. A channel subscription that a live write gives a stored post for the first time receives
  the stored answer about its current title and text after it (`AppendStoredAnswerAsync`). An answer that read an
  earlier revision than the event's, stored or still being asked when the price moved, also adds `:r{revision}`
  (`ListingAiExtras.ItemSuffix`), so the next answer about the present one is not taken for a repeat. An answer that was
  not stored, because a later revision's already is, delivers nothing. The stored post never holds the extras, and no
  revision is raised. An absent, throwing or failing
  filter sends nothing, so an answer never raises `post.unmatched` on a channel. A selector judges the post without the
  answer. When its log lacks the post as it is (never seen, unmatched but matching now, or held and refused now), that
  event goes first and plain, and `post.extracted` follows unless the post is unmatched: no other event holds an answer.
  Plain means without the answer: unless it is `post.new`, its item id takes the answer's suffix and the time of the
  write (`:t{ticks}`), so a withdrawal is not dropped as one that a write or the same answer already sent at that revision
- `ApiDeliveryBroker` and `ApiPostBroker` share `AddScfdDataClient()`; `PostDeliveryBrokerConformance` and
  `DeliveryVerdictConformance` (finders, and which writes judge again) run the same contract cases against the module, HTTP
  client and in-memory consumer fakes. Each suite has a host of its own, and the first one's client run is near the
  host's limit of 600 requests a minute, so new cases go to the second

### How far a log was read

`subscriptions.last_read_at` and the position `(last_read_tx, last_read_id)`, a pair of the log's `(tx, id)`, say when the
tenant last pulled and the furthest event a pull returned. `PostgresSubscriptionLagRepository` is their only writer and
reader.

- A pull marks after it read its page: at once when the page moved the position, otherwise once a minute. A poller that
  asks every five seconds then writes 1,440 times a day in place of 17,280, and the readers of `lastReadAtUtc` say its age
  in minutes. An idle poll makes two round trips, for the subscription and for its page.
- The mark takes the row with `SKIP LOCKED`, so a pull never waits for a selector or state change that holds it, and has a
  second to finish. A skipped or failed mark (logged as a warning) loses nothing: the next pull is ahead of the position.
- `IDeliveryBroker.PullAsync` is the subscriber's own read. The HTTP route and `marketplace status` go through
  `ModuleDeliveryBroker.PullAsync` with their caller instead: an operator's look marks nothing.
- The position only moves forward, for two readers of one log, and stops at the log's last event, so a cursor made up past
  the end hides no later event.
- `GetSubscriptionAsync` and `GetAllSubscriptionsAsync` count what the next pull would return, below the same snapshot
  horizon, in the order of its index, and stop at 1,001. On a log of 1,000,000 unread events that is 0.4 ms and 17 pages,
  against 660 ms and 89,000 pages for the whole count. The read turns sorting off for itself: over a log without
  statistics yet the planner would read and sort all of it. Writes and pulls read the subscription without the count.

### Which pipeline found a post

Several pipelines may read one source (Haven's three OLX searches, Afisha's two channels), so a link's source does not say
whose post it is. `scfd.post_link_pipelines` holds one row per link and pipeline that found it; `PostgresLinkPipelineRepository`
is its only writer, and delivery, backfill and overview reads join it directly. Every write holds the posts lock. A row
locks its pipeline's row, so a write to several pipelines goes in the order of their ids.

| Writer | Records |
|---|---|
| `ModulePostBroker.SaveCaptureAsync` with a run | the run's pipeline, when the run finds links (capture, preview, follow-up, sweep, link or intake) or the capture brought the link: a refresh can read a page whose address, and so its key, moved |
| the same without a run (operator import) | every pipeline of the source with `is_imported`, only while no run has found the link |
| `NewPipelines.SaveAsync`: `DeclarePipelineAsync` and the plan sync | the new pipeline with `is_imported`, for every link of its source that was imported and no run has found |
| `LinkSightingWriter.RecordListedAsync`, on each completed results page | the run's pipeline for every listed link the store already holds, whether the run then reads its page or not |
| `LinkSightingWriter.RecordDetailAsync`, on each captured discovery | every pipeline whose results page listed that discovery before it was captured |

- `is_imported` marks a row no run stands behind. A run that finds the link clears it on its own pipeline's row; from then on
  neither an import nor a pipeline declared later adds a row, and the pipelines that owned the link by the import keep it.
  A link without rows whose capture names a run was found by a pipeline nobody recorded, so no new pipeline takes it.
- A check, a refresh, a metrics pass, an availability observation and a tags or listing answer find no stored link: they read
  known links of the whole source. They deliver to the subscriptions that hold the post or whose pipeline found one of
  its links.
- A post is in reach of a pipeline when any of its links that is not retired is. A merge and an unmerge move links, and
  their rows go along; a subscription that holds a post keeps receiving it after its links part.
- `DeliveryEventWriter.AppendFoundAsync` announces a stored post to the pipelines that just found it: `post.new`, reason
  `ingest`, for a live or suspect post their subscriptions never saw, then the post's stored listing answer. A capture that also changes the post does the same
  through `AppendAsync`, so each subscription gets one event of the write. It also judges the post again for the selectors
  that name one of those pipelines: a verdict that turned goes out at the unchanged revision, an equal one writes nothing.
  A find by a pipeline a selector only excludes can take a held post away and never brings one: no `post.new`.
- For a channel the section still decides after the membership: a scope restricted to a path holds when `HasUrl` accepts
  at least one link of the pipeline's source that is not retired, whoever found that link
  (`DeliveryEventWriter.IsWithinSection`, for a live write and a backfill alike).
- A selector's pipeline ref reads the rows alone, per link and without the section
  (`PostgresSelectorRepository.ReadSectionsAsync`): one query for all selectors of a write, none when no selector names a
  pipeline. Preview, diff, explain, adopt and a selector change read them the same way.

### Selector subscriptions

A selector subscription (`type='selector'`, with `name`, `selector jsonb` and `selector_version`)
follows Layer 1 tags and sources over the shared pool instead of one pipeline.
`PostgresSelectorRepository` reads and writes what it needs; the rules live in `engineering/architecture/contract.md` § Subscription
selectors.

- Every write: `DeliveryEventWriter.AppendAsync` runs the channel loop, then judges the revision against each active
  selector subscription with `SubscriptionSelectorMatcher.Evaluate` and `Choose`, so a write reaches a
  selector whatever run caused it. The verdict, the selector version, the clauses and the merged ref context are stored in
  `scfd.subscription_event.matched`; a pending post (no tags yet) writes nothing until the tags' own `post.changed`.
- Subscribe: a declaration with `selector` needs a free `name` (unique per tenant among non-archived subscriptions) and
  refuses `pipelineId` and `filterKey`; `SubscriptionDeclarationValidator` (`Scfd.Validation`) judges the request, then
  `PostgresSelectorRepository.FindUnknownReferenceAsync` the normalized selector (every domain, `except` and
  `excludeDomains` key an active taxonomy node, every ref a stored publisher, source or pipeline). Backfill `Live` or
  `Since` appends `post.new` (`backfill`) for each live or suspect match, judged before the posts lock, and version 1
  enters `scfd.subscription_selectors`.
- Change: `SetSelectorAsync` writes nothing for an equal selector, and otherwise raises the version and re-judges one
  window on the same cursor: every post the log has an event of, plus live and suspect posts it has none of, changed since
  the window (30 days by default, at most 365 days and 10,000 such posts, else refused whole). Its item ids carry
  `:s{version}`, and the version row keeps the window, the counts and `updated_by`. The window read takes one row over its
  limit, so a caller sees it was exceeded.
- Change and adopt judge with `SelectorJudge` before they take the posts lock, 200 posts a round trip. Under the lock
  they read the window again, judge only the posts that are new to it, have another revision or were found by another
  pipeline the selector names (a find raises no revision), and write in chunks of 200:
  the lock covers the write, never the judging. The write stays under the lock because a log orders by transaction.
- State: `SetStateAsync` swaps `active` and `suspended`, takes any state to `archived`, and refuses a way out of
  `archived`; only an active subscription receives writes, and an archived one frees its name.
- Read: `PullAsync` renders `DeliveryEvent.Match` from `matched` and sets the payload's top-level `context` to its stored
  context, after the schema's render.
- Extraction: no write here queues an AI pass, whatever the selector names (`ExtractionDemandTests`). A preview and a diff
  count the matched events and listings no operator asks to extract
  (`PostgresSubscriptionPreviewReadRepository.ReadUnaskedAsync`): no done answer about their content, and no wanted pair for
  their tags or a source of their text that is not `auto`.
