# 02 engine -- Module lanes, Testing fakes and suites, six development docs

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

Nothing was built or run.

## Summary

- **Verdict:** the engine core is sound. Claims, fences, leases, the auto-off verdict, the run feed and both pull cursors hold up under close reading. The weak spots are at the edges: partial writes when the post store refuses a capture, AI queue rows that retry forever, and long work done under the one global `posts` lock.
- **Top risk 1 (02-1):** when the store refuses capture k of a multi-capture page, captures 1..k-1 are already committed (in their own transactions) but never counted. Captures k+1..N are lost on every run.
- **Top risk 2 (02-2):** a tags or extraction row whose processing throws is never backed off or capped, and the error is never recorded. It is claimed again every 2 minutes forever.
- **Top risk 3 (02-9):** selector Live backfill, channel backfill, selector change and adopt all run unbounded work, or per-post N+1 reads, while holding the global `posts` lock. That lock serializes every capture write.
- **Docs:** a lot of drift. Containers were dropped in `5a083e28`, but lead docs, development docs and 68 code messages still talk about containers and "the container lock". `engine.md` overstates the budgets of a Post Preview Capture walk. `source-catalog.md` names types that no longer exist.

## Confirmed defects

### 02-1 (medium) A post-store refusal mid-page leaves earlier captures committed but uncounted, and drops the rest of the page on every run
- **Status:** open at HEAD `0401a774`.
- **Layer:** packages/Module (Engine lane, with Posts)
- **Where:** [`WorkCompletion.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkCompletion.cs#L75-L81) saves each reading through `posts.SaveCaptureAsync`. That call opens its own connection and transaction and commits per capture ([`ModulePostBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L50-L52) · [L86](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L86) · [L118](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L118) · [L124](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L124)). A `Failure` throws `StoreRefusalException`, which rolls back only the completion's transaction. [`WorkExecutor.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkExecutor.cs#L178-L192) then re-completes with `Captures = []`: the item is failed, and `captured`, `new_posts` and `unchanged` count nothing.
- **Reproduction:**
  1. A capture or sweep step returns N captures on one page, and capture k fails validation. For example its `extras.listing` holds a numeric or comma-joined fixed-set value ([`ModulePostBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L47-L48)), or the source's catalog entry is switched off mid-run ([L57-L58](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L57-L58)).
  2. Captures 1..k-1 are written, with their `post.new` events carrying the run id.
  3. The run's counters stay 0 for them, and the item is `failed` with the store's message.
  4. Captures k+1..N are never saved. The next run re-reads the page, hits k again, and loses the same tail again.
- **Fix:** treat a refused capture as a per-capture outcome. Record it (count and message on the step attempt), skip it, and keep saving the rest. Count what was committed. Fail the item only when nothing could be saved. Alternatively, run the saves on the completion's own connection and transaction, so that a rollback really undoes them. Then the doc line "a refusal by the post store rolls the completion back" (`engine.md` § Claims and completion) becomes true.

### 02-2 (medium) A tags or extraction queue row that throws is re-claimed every lease, forever, with no backoff, no cap and no recorded error
- **Status:** open at HEAD `0401a774`.
- **Layer:** packages/Module (Tagging and PostExtraction lanes)
- **Where:**
  - [`PostTagsBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Tagging/PostTagsBroker.cs#L143-L146) and [`PostExtractionBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/PostExtraction/PostExtractionBroker.cs#L160-L163) only log.
  - The row keeps its lease until it expires (`LeaseDuration` 2 min). Then the claim takes it again with `attempts+1` ([`PostgresPostTagsRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Tagging/PostgresPostTagsRepository.cs#L133-L139), [`PostgresPostExtractionRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/PostExtraction/PostgresPostExtractionRepository.cs#L86-L92)). Neither claim filters on `attempts`.
  - `not_before` and `last_error` are written only by the write paths, which a throw never reaches.
  - The subject lane does this correctly: it settles with a retry time and the error type ([`SubjectBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/SubjectBroker.cs#L252-L257)).
- **Reproduction:**
  1. Any exception after the claim triggers it. Examples: `ReadSubjectAsync` failing on a stored `base` it cannot deserialize, or `WriteTagsAsync` / `WriteExtractionAsync` throwing on a constraint.
  2. The row is claimed every 2 minutes, `attempts` climbs without bound, and `last_error` stays null, so `processing status` cannot say why.
  3. When the throw comes after the model call, each retry repeats the call. It is paid unless the AI runner's cache answers.
- **Fix:** in the catch, settle the claimed row the way the subject lane does: owner- and `queued_at`-fenced, `not_before = now + RetryDelay × attempts` (capped at a day), and `last_error` set to the exception type. Also add an attempts ceiling that parks the row, shown in the rerun status.

## Plausible

### 02-3 (medium) The console's source overview scans whole tables on every request
- **Status:** unchanged at HEAD `0401a774`; the run still settles it.
- **Layer:** packages/Module (Sources lane)
- **Where:** [`ModuleContentSourceOverviewBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/ModuleContentSourceOverviewBroker.cs#L49-L59) (in `B/packages/Module/Sources/`) runs, per request, these queries from `PostgresContentSourceOverviewReadRepository.cs`:
  - `LastRunsAsync` (`:169-185`): DISTINCT ON over all of `scfd.runs`.
  - `LastPostFollowUpCapturesAsync` three times (`:189-210`): all runs of the kinds.
  - `PostCountsAsync` (`:251-275`): DISTINCT ON over every `post_links` row LEFT JOIN every `captures` row, sorted.
  - `ProcessedCountsAsync` (`:278-289`).
- **Cost:** proportional to the whole capture and run history, on the page the console refreshes after run-change pushes.
- **Run to confirm:** `EXPLAIN (ANALYZE, BUFFERS)` of `PostCountsAsync` and `LastRunsAsync` on a production-size copy, and time `GET api/content-sources` while the hub is pushing.
- **Fix:** keep per-source and per-pipeline counters current on write (or in a summary table the completion updates). Read only the sources on the page.

### 02-4 (low) Shared-pool "one running item per lane" can break across two worker processes
- **Layer:** packages/Module (Engine lane)
- **Where:** [`WorkClaimer.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkClaimer.cs#L51-L57) · [L85](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkClaimer.cs#L85). The `NOT EXISTS (... busy.state='running')` check reads the statement's snapshot.
- **The race:**
  - `FOR UPDATE OF r,w,h SKIP LOCKED` skips the lane row only while the first claimer's transaction is open.
  - A second claimer whose statement started before that commit can reach the lane row just after the commit and lock it. That row was locked, not updated, so there is no EvalPlanQual recheck.
  - The second claimer then claims another item of the same lane.
- **Scope:** inside one process the single shared slot serializes claims. Host verbs that call `ScfdEngine.ProcessNextAsync` from a second process can still race the server's worker.
- **Run to confirm:** two connections interleaved by hand. Begin the claim on A, run B's claim statement before A commits, then commit A.
- **Fix:** take the lane exclusivity from a row that changes. For example, `host_lane.running_owner` set in the claim and cleared on completion, or an advisory lock per `(host_key, lane)` held for the claim transaction, then re-check.

### 02-5 (low) A fetch-host session lock can leak onto a pooled connection
- **Layer:** packages/Module (Capabilities lane)
- **Where:** [`PostgresFetchHostRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Capabilities/PostgresFetchHostRepository.cs#L20-L23) · [L59-L63](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Capabilities/PostgresFetchHostRepository.cs#L59-L63). Once `pg_advisory_lock` (session level, no timeout) has succeeded, a throw from the `INSERT` or read that follows disposes the connection without unlocking.
- **Effect:** Npgsql returns the connection to the pool and resets it (DISCARD ALL) only when it is next used. Until then every fetch to that host waits on the lock with no timeout. Pruning after the idle lifetime also releases it.
- **Trigger:** a cancellation that lands just after the lock is granted (the claim's `lifetime` token) or a transient error.
- **Run to confirm:** inject a failure after the lock (a test double over the data source), then call `AcquireAsync` on the host from a second connection.
- **Fix:** unlock in the catch (`pg_advisory_unlock` with `CancellationToken.None`) before disposing. Alternatively use `pg_try_advisory_lock` in a short polling loop under the step token.

### 02-6 (low) A check or refresh on a path-restricted pipeline can starve
- **Layer:** packages/Module (Engine lane)
- **Where:** [`RunPlanner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L176-L199). `LIMIT @limit` (`MaxProbes ?? MaxItems ?? 2000`) is applied in SQL. The `IsInScope` filter ([L194](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L194)) runs afterwards, in memory.
- **Effect:** due links outside the pipeline's restricted path (`IsRestrictedToPath`, as section pipelines are) never get their `next_check_at` advanced. They keep the head of `ORDER BY s.next_check_at NULLS FIRST`, so in-scope links beyond the limit are never checked.
- **Run to confirm:**
  1. Take a source with more out-of-scope due links than `MaxProbes`, plus a restricted pipeline with a check schedule.
  2. Each check run ends `no_items`, and the in-scope links keep `next_check_at` in the past.
- **Fix:** filter by scope in SQL (prefix match on `l.url`), or page the query until the limit is filled.

### 02-7 (low) The claim query sorts every due item and detoasts `runs.frozen` per candidate
- **Layer:** packages/Module (Engine lane)
- **Where:** [`WorkClaimer.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkClaimer.cs#L52-L85). The pool rule reads `r.frozen->'stage'->>'parallel'` from a JSONB that holds the whole frozen pipeline, source and adapter descriptor. `ORDER BY w.priority DESC,w.due_at,w.id` spans all lanes, so the only claim index (`ix_harvest_work_item_claim (host_key, lane, priority DESC, due_at)`, [`001-baseline/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/001-baseline/Apply.sql#L349)) cannot serve it.
- **Run to confirm:** `EXPLAIN ANALYZE` of the claim with a frontier of about 50k queued items over a few hundred runs.
- **Fix:** store `parallel` as a column on `scfd.runs` at queue time. Add a partial index `(priority DESC, due_at, id) WHERE state='queued'`.

### 02-8 (low) Text search snapshots every match
- **Layer:** packages/Module (Search lane)
- **Where:** [`PostSearchService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Search/PostSearchService.cs#L126) calls `SearchKeywordsAsync(..., limit: null)`. An empty text (`listingBrowse`) therefore stores every listing post's position in the snapshot.
- **Run to confirm:** time a browse with no text on a production-size pool, and the snapshot insert's row count.
- **Fix:** cap the snapshot (for example 10 × page size × max pages) and report `isCandidateLimitReached` as the AI mode does.

## Design improvements

### 02-9 (medium) Long and unbounded work runs under the one global `posts` lock
- **Layer:** packages/Module (Delivery lane)
- **The lock:** `AdvisoryLocks.LockPosts` ([`AdvisoryLocks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/AdvisoryLocks.cs#L8) · [L22](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/AdvisoryLocks.cs#L22)) is one lock for the whole pool. Every capture write, observation, tag write and extraction write takes it.
- **Work done under it:**
  - Channel subscribe with backfill reads every live post of the pipeline's source ([`ModuleDeliveryBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L44) · [L57-L71](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L57-L71); [`PostgresSubscriptionRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/PostgresSubscriptionRepository.cs#L88-L104)).
  - Selector subscribe with `Live` reads every live post of the pool ([`ModuleDeliveryBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L259) · [L284-L301](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L284-L301); [`PostgresSubscriptionRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/PostgresSubscriptionRepository.cs#L107-L116), no limit).
  - `SetSelectorAsync` re-judges up to 10,000 posts, one `ReadPostAsync` each ([`ModuleDeliveryBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L145) · [L184-L205](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L184-L205)).
  - `adopt` does the same over unbounded candidates ([`SubscriptionOperationsBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/SubscriptionOperationsBroker.cs#L184-L192)).
- **Effect:**
  - Each of these holds the lock for the whole read. Meanwhile every run completion waits in `SaveCaptureAsync` while holding its run row lock.
  - Cancellation and the claimer's `SKIP LOCKED` then skip those runs.
  - The open transaction also holds back `pg_snapshot_xmin`, which delays every subscription pull and the subject feed.
- **Fix:**
  - Give the Live backfill the same cap as a selector change (`SelectorRules.MaxWindowPosts`).
  - Write backfills in chunked transactions behind a per-subscription watermark. The writer would deliver to a subscription only past its watermark until the backfill completes.
  - Read re-judged posts set-based (`ReadPostsAsync` in chunks, as the backfill already does).

### 02-10 (medium) Channel delivery depends on whether the write carried a run, and a channel's first event can be `post.changed`
- **Layer:** packages/Module (Delivery lane) and packages/Testing (`FakeDeliveryBroker`)
- **Where:** [`DeliveryEventWriter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryEventWriter.cs#L32-L36) decides who is a candidate:
  - a write with a run reaches only the subscriptions of that run's pipeline, plus those that already hold the post;
  - a run-less write (tags, extraction, observation) reaches every pipeline of the post's source.
  - `Deliverable` (`:128-135`) then returns the write's own type for a post the subscription never held.
  - [`FakeDeliveryBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Delivery/FakeDeliveryBroker.cs#L271) mirrors this.
- **Reproduction:**
  1. Source S has pipeline A (whole site) and pipeline B (scope `/x/`), with a channel subscription on B.
  2. A run of A captures `/x/1`. B gets nothing.
  3. The post's tags are written later (no run). B now receives `post.changed` as its first event.
  4. With tagging off, B never receives the post.
- **Fix:** pick one rule. Either a channel takes every write on its source inside its scope (drop the run test), or it takes only its pipeline's runs (drop the source fallback). In both cases a never-held post enters as `post.new`, as selectors already do (`contract.md:356`). Update `PostDeliveryBrokerConformance` and the fake together.

### 02-11 (low) Enqueueing is row-by-row inside the scheduler lock
- **Layer:** packages/Module (Engine lane)
- **Where:**
  - `RunPlanner.EnqueueAsync` issues 3–4 statements per target ([`RunPlanner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L292-L329)).
  - The check and refresh seed calls it per link, up to 2,000 (`:192-199`).
  - The follow-up seed does the same per discovery, up to 500, plus an UPDATE each ([`PostgresDiscoveryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresDiscoveryRepository.cs#L197-L208)).
  - The catalog seed does the same per unfinished page (`:73-74`).
  - `QueueDueAsync` reads the pipeline and the source through EF for each of up to 100 candidates ([`RunScheduler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunScheduler.cs#L101-L102)), each with an extra catalog query ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L314-L319)).
- **Effect:** all of this happens while holding the scheduler advisory lock. Pipeline updates, stage saves, catalog switches, auto-off and unpause all wait on that lock.
- **Fix:** insert host rows and work items set-based (`INSERT ... SELECT FROM unnest(...)`). Read the candidates' pipelines and sources with one joined query.

### 02-12 (low) The claim budget uses a wall-clock timer
- **Layer:** packages/Module (Engine lane)
- **Where:** [`WorkExecutor.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkExecutor.cs#L34) (`lifetime.CancelAfter(LeaseDuration - 5 s)`) runs on the system timer. Convention `time.md:21` requires `TimeProvider` for timers, and engine tests on `FakeTimeProvider` cannot drive this one.
- **Fix:** `using var budget = new CancellationTokenSource(lease - 5 s, clock);` linked with the host token.

### 02-13 (low) Queue-row settles are fenced differently per lane
- **Layer:** packages/Module (Tagging and PostExtraction lanes)
- **Where:** tags and extraction `DropAsync` and settle ([`PostgresPostTagsRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Tagging/PostgresPostTagsRepository.cs#L149-L156) · [L246-L249](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Tagging/PostgresPostTagsRepository.cs#L246-L249), [`PostgresPostExtractionRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/PostExtraction/PostgresPostExtractionRepository.cs#L102-L109) · [L133-L136](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/PostExtraction/PostgresPostExtractionRepository.cs#L133-L136)) delete by hash and release the lease without checking `lease_owner`. Subjects check owner and `queued_at` ([`PostgresSubjectRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/PostgresSubjectRepository.cs#L409-L421)).
- **Effect:** a slow worker whose lease expired can release another worker's lease, so a third worker re-claims the row.
- **Fix:** one fenced settle helper over `post_work`, shared by the three lanes.

### 02-14 (low) A refusal parks a discovery as if the listing failed
- **Layer:** packages/Module (Engine lane)
- **Where:** [`PostgresDiscoveryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresDiscoveryRepository.cs#L236-L251). Every outcome other than `Ok` or `Gone` (rate limit, challenge, block, network error) counts as a detail failure, and the 8th in a row parks the discovery at `infinity` until its fingerprint changes. The engine's rule is that a refusal is the lane's outcome, never the item's (`engine.md` lead rules).
- **Fix:** on a refusal, keep the state and the attempt count, and set `next_detail_at` to the lane's `paused_until`.

### 02-15 (low) A slot conflict seeds work into an existing run
- **Layer:** packages/Module (Engine lane)
- **Where:** [`RunPlanner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L130-L159). When `ON CONFLICT (pipeline_id,type,scheduled_for) DO NOTHING` inserts nothing, the existing row's id is read and work is still enqueued into it. That row is necessarily finished, since the active check at [L57-L63](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L57-L63) ran first.
- **Effect:** the items are never claimed, because the claim requires a queued or running run. They are never cleaned up. Reachable only with equal timestamps (a frozen test clock, or a manual start in the same microsecond as a past slot).
- **Fix:** when `inserted == 0`, return the existing id without seeding.

### 02-16 (low) A result already fetched is discarded when a limit trips at completion
- **Layer:** packages/Module (Engine lane)
- **Where:** [`WorkCompletion.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkCompletion.cs#L61-L68) · [L116](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkCompletion.cs#L116). `LimitAsync` runs before the save. A detail that was already fetched (requests paid) is neither saved nor recorded (`CompleteDetailAsync` is skipped) when the run's time, byte or request budget was crossed by earlier items.
- **Fix:** save what was fetched, then stop the remaining work.

### 02-17 (low) A filtered subject feed poll that finds nothing keeps the old cursor
- **Layer:** packages/Module (Subjects lane)
- **Where:** [`ModuleSubjectsBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/ModuleSubjectsBroker.cs#L128) and [`PostgresSubjectReadRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/PostgresSubjectReadRepository.cs#L199-L211).
- **Effect:** with `type` or `domain` set, every poll rescans every non-matching row after the cursor. The cost grows with the feed.
- **Fix:** return a cursor at the scanned horizon (the last row examined, or the snapshot xmin) when the filtered page is empty.

## Doc drift

### 02-18 (medium) Containers are gone; the docs and error texts still use them
- **Layer:** docs (Module lead docs and `engineering/development/`), plus packages/Module messages
- **Background:** `5a083e28` removed containers, and `042-drop-containers` dropped the tables. The `posts` and `subjects` advisory locks are global ([`AdvisoryLocks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/AdvisoryLocks.cs#L8) · [L10](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/AdvisoryLocks.cs#L10)).
- **Lead docs that still say "container":**
  - `posts.md:4, 23, 80-84, 94-95`: "capture writes and subscription backfills share a container advisory transaction lock".
  - [`delivery.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/delivery.md#L23-L24) · [L66-L79](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/delivery.md#L66-L79).
  - [`subjects.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L33) · [L40](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L40) · [L57](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L57) · [L67](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L67) · [L75](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L75): "resolves under the container's advisory lock (`subjects:{container}`)".
  - [`engine.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/engine.md#L82) · [L161](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/engine.md#L161), `README.md`, `post-extraction.md`, `search.md` and `sources.md`.
- **Development docs:**
  - [`development/subjects.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L110) · [L112](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L112): "Every read is scoped to a container ... `NotFound` for an unknown container".
  - [`subscription-selectors.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subscription-selectors.md#L82) · [L84](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subscription-selectors.md#L84), [`ai-operations.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/ai-operations.md#L96) and [`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L54) · [L57](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L57).
- **Code:** 68 comments and messages in `packages/{Module,Abstractions,Testing}`. API errors such as [`ModulePostBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L56) · [L60](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/ModulePostBroker.cs#L60) ("Source not found in the container.") reach clients.
- **Fix:** rewrite the sentences to the one pool and the global locks. Drop "container" from messages.

### 02-19 (medium) `engine.md` overstates the budgets of a Post Preview Capture walk
- **Layer:** docs (`B/packages/Module/Engine/engine.md`)
- **Where:** [`engine.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/engine.md#L49) says a `resume` walk reads "under the pipeline's page, item and request budgets". The code drops `MaxPages` for every preview run ([`RunPlanner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L114)) and skips the item budget for preview ([`WorkCompletion.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkCompletion.cs#L73) · [L311](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkCompletion.cs#L311)). The stage `BatchSize` defaulted at [`RunPlanner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L218) is never read for preview. [`ScfdEngineTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Engine/ScfdEngineTests.cs#L244-L302) relies on this: `MaxPages = 1`, yet the walk reads two pages.
- **Fix:** say that a walk is bounded only by the request budget (`resume`) or the engine ceiling, and by bytes and time. Drop the preview default `BatchSize`.

### 02-20 (low) `source-catalog.md` names types that no longer exist
- **Layer:** docs (`engineering/development/source-catalog.md`)
- **Where:** [`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L101) · [L110](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L110) · [L116-L117](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L116-L117) describe a `ContentSourceSpec.Type` with `Web` and an allowed-pairs class `PostSourceTypeConstants`, owned by the social media package.
- **The code:**
  - The field is `PlatformInstanceType`, and a website is `Other` ([`PlatformInstanceType.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/platforms/packages/Abstractions/Enums/PlatformInstanceType.cs#L11)).
  - The read method enum is `ContentSourceReadMethod` in Eca.Domain (`B/to-extract/eca/packages/Domain/ContentSources/Enums/ContentSourceReadMethod.cs`).
  - No `PostSourceTypeConstants` exists.
- **Fix:** rename these in the doc, and point at the real owners.

### 02-21 (low) Small lead-doc drift
- **Layer:** docs (Module lead docs)
- **Items:**
  - [`ContentPublishers/content-publishers.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ContentPublishers/content-publishers.md#L13) · [L21](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ContentPublishers/content-publishers.md#L21) names `FindAsync` and `GetOrCreateAsync ... ON CONFLICT DO NOTHING`. The code is `FindPublisherAsync` plus `publishers.CreateAsync` with a unique-violation catch ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L366-L386)).
  - [`Registration/registration.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/registration.md#L26) names a `PipelineRules` type that does not exist.
  - [`Posts/posts.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Posts/posts.md#L8) names `ResolvePost`; the method is `ResolveAsync`.
  - [`Catalog/catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Catalog/catalog.md#L16-L17) says the gate is read in "`ScfdEngine` (candidates, claim)". It is [`RunScheduler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunScheduler.cs#L54) and [`WorkClaimer.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkClaimer.cs#L80).
- **Fix:** correct each name.

### 02-22 (low) `engine.md` § Scheduling generalizes "a scheduled slot with nothing due queues no run"
- **Layer:** docs (`engine.md`)
- **Where:** that holds only for Post FollowUp Capture and Post Content Processing slots ([`RunPlanner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L81-L87)). A scheduled check or refresh with no due link inserts a `completed no_items` run and stamps `last_queued_at` ([`RunPlanner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L206-L210), [`RunScheduler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunScheduler.cs#L131-L133)).
- **Fix:** name the two stages in the sentence, or make check and refresh pass the same way.

### 02-23 (low) `delivery.md` says a channel's "filter alone decides its feed", but the run's pipeline also decides it
- **Layer:** docs (`delivery.md`)
- **Where:** the code also restricts by the run's pipeline (02-10). `engine.md` § Claims and completion says a store refusal "rolls the completion back", but earlier captures stay committed (02-1).
- **Fix:** rewrite both sentences once 02-10 and 02-1 are decided.

## Missing tests

### 02-24 (medium) Store refusal on one capture of a multi-capture page
- **Tier:** `Scfd.Tests.Integration` Engine, beside `EngineIsolationTests`, which refuses every capture.
- **Assert:** saved count, tail captures, run counters and item state when only capture k is refused.

### 02-25 (medium) Channel on pipeline B when pipeline A's run captures a post in B's scope
- **Tier:** `PostDeliveryBrokerConformance`, so it runs against Module, Client and the fake.
- **Assert:** delivery, then a run-less write, then the type of the first event.

### 02-26 (low) Start refusals in `RunBrokerConformance`
- **Tier:** `RunBrokerConformance` ([`RunBrokerConformance.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Runs/RunBrokerConformance.cs#L274-L392)).
- **Cases:** a turned-off source, a paused source, an import source (`Forbidden`), and a disabled stage (`Conflict`).
- **Fake gap:** `FakeRunBroker.StartAsync` ([`FakeRunBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Runs/FakeRunBroker.cs#L29-L78)) implements neither the import-source refusal nor the disabled-stage refusal that the module returns ([`RunPlanner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs#L45-L51)).

### 02-27 (low) Worker exception path of the tags and extraction workers
- **Tier:** Integration, Tagging and PostExtraction.
- **Assert:** after a throw, the row gets `not_before`, `last_error` and an attempt ceiling (02-2).

### 02-28 (low) Filtered subject feed with no match after the cursor
- **Tier:** `SubjectsBrokerConformance`.
- **Assert:** the cursor advances (02-17).

### 02-29 (low) Fetch-host lease failure after the lock
- **Tier:** Integration, Capabilities.
- **Assert:** a second acquire on the host does not wait (02-5).

### 02-30 (low) Two interleaved shared-pool claimers on one lane
- **Tier:** Integration, Engine.
- **Assert:** at most one running item (02-4).

### 02-31 (low) Check on a restricted pipeline whose source has more out-of-scope due links than `MaxProbes`
- **Tier:** Integration, Engine.
- **Assert:** the in-scope links get checked (02-6).

### 02-32 (low) Selector subscribe `Live` on a large pool, and channel backfill
- **Tier:** a timing or soak case.
- **Assert:** the bound and how long the `posts` lock is held (02-9).

## False positives

- **"The completion deadlocks when `SaveCaptureAsync` (another connection) inserts under a run the completion holds `FOR UPDATE`."** It does not. The only foreign keys to `scfd.runs` are `work_item`, `enumerations` and `processing_results` ([`042-drop-containers/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql#L188) · [L236](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql#L236) · [L264](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql#L264)). The post store writes none of them, and it never locks a run row: `IsRunOfContentSourceAsync` is a plain SELECT ([`PostgresRunRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresRunRepository.cs#L132-L136)).
- **"The scheduler's registry reads (EF, a second connection) self-deadlock on the scheduler lock."** They do not. `GetPipelineAsync` and `GetContentSourceAsync` take no advisory lock ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L250-L258) · [L592-L602](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L592-L602)). Only the update and re-declare paths do.
- **"The pull cursor below `pg_snapshot_xmin` can skip a transaction that commits late."** It cannot. Every `tx < xmin` is finished at read time, and a later commit has `tx >= xmin` ([`PostgresSubscriptionRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/PostgresSubscriptionRepository.cs#L128-L133), [`PostgresSubjectReadRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/PostgresSubjectReadRepository.cs#L205-L206)).
- **"Unpause deadlocks with a fetch in flight."** It does not. The order is the fetch lock, then the scheduler lock, and no code holding the fetch lease takes the scheduler lock ([`HostUnpauser.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/HostUnpauser.cs#L30-L31); `ContentSourceRequestGate.cs` and `PostgresFetchHostRepository.cs` take none).
- **"The two-key fetch-host lock collides with the single-key scheduler, posts or subjects locks."** It does not. PostgreSQL keeps the bigint key space and the int4-pair key space apart ([`AdvisoryLocks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/AdvisoryLocks.cs#L6-L34)).
- **"Tags and extraction default to no model, so an enabled pass never runs."** They do not. `PostConfigure` fills `PostTagsConstants.DefaultModel` when `Models` is empty ([`ScfdPostTagsServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Tagging/ScfdPostTagsServiceCollectionExtensions.cs#L28-L29)), which matches [`post-tags.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/post-tags.md#L19).
- **"The worker spins once a claim ends."** It does not. Finished tasks are dropped before `WhenAny` ([`ScfdWorker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/ScfdWorker.cs#L69-L71)).
- **"A run-feed subscriber misses writes that follow `SubscribeAsync`."** It does not. The buffer is registered at the call ([`PostgresRunChangeFeed.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresRunChangeFeed.cs#L37-L44)), and an overflow yields one `Resync` ([L139-L140](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/PostgresRunChangeFeed.cs#L139-L140)).

## Checked, nothing found

- **Runs and scheduling:**
  - `RunScheduler`: per-row savepoint, retry stamp, invalid-cron disable, auto-off in the same transaction.
  - `ScheduleCalculator`: windows, `startsOn`, DST gaps through `LocalInstant`.
  - `PipelineAutoOff`: the verdict SQL matches `engine.md`; threshold 0–1000; checked after commit.
  - `HostUnpauser`; `ModuleRunBroker` cancel and pause gates; keyset and ranged run pages.
- **Claims and completion:** run-then-item fences, lease and owner fencing, unreadable frozen run or plan fails at claim with the type and path only, rate-limit resume ceiling, lane backoff doubling capped at 2^6.
- **Run change feed:** `PostgresRunChangeFeed` reconnect, ping, overflow and resync, and option validation.
- **Collection orchestration:** `GenericStepBroker` outcomes (404/410 identity checks, 304 replay, redirect on check). `ContentSourceRequestGate` pacing and pause checks against `capabilities.md`.
- **Discovery:** revision fencing of in-flight details, retry table and parking threshold (8), `prior` / `recorded` CTE snapshot semantics.
- **Dedupe and deletion checks:** dedup similarity gates (numbers, contacts, media, shingles at 0.89) against `posts.md`. `ObserveLinkAsync` state machine (410 immediate, two 404s, abstain without a check capability, replay by `(link_id, run_id)`).
- **Delivery:** `AppendOneAsync` item-id dedupe and the catalog `PostOff` gate. `Deliverable` table against `delivery.md`. Pull cursor binding and replay. Selector window constants (30 / 365 / 10,000, preview 5,000, diff 7 days) against `subscription-selectors.md`.
- **Subjects, AI passes and catalog:**
  - Subjects: worker claim and settle fencing, daily roll, option defaults and validation against `engineering/development/subjects.md` (all match).
  - Tags and extraction option defaults against `post-tags.md` and `extraction.md` (match).
  - Reprocessing: set-based queueing against `reprocessing.md`.
  - Catalog: gate fragments used by the scheduler, claim, capture, tagging and delivery.
- **Identifier sweep:** every backticked type and member in all Module lead docs and the six development docs was checked against the code. The only misses are reported in 02-20 and 02-21; `AiApiPolicies` and `ModuleEvalsBroker` come from the AI package.
- **Testing:** `FakeRunBroker` against the module (02-26). The `FakeDeliveryBroker` channel rule mirrors the module (02-10). The README suite rules were spot-checked against `RunBrokerConformance` and `SelectorDeliveryConformance` case names.
- **Depth note:** `Budget`, `ApiKeys`, `ApiOperations`, `Readers` parsers, `Extraction` rules, `PostExtraction` validation and `Search` ranking were checked only for unbounded reads and stale names. Their parsing and scoring logic was not traced line by line.
