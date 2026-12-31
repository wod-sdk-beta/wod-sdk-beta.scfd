# Engine/

The run engine turns schedules into runs, freezes plans, claims work items, resolves each step's requirements and
calls the adapter's brokers.

| Implements (Abstractions) | How |
|---|---|
| `Steps.IStepContext` | one per claim: the resolved plan, a direct client with no cookie jar, the renderer when bound, `Observe` into the host gate |
| the caller side of `Steps.ISourceAdapter` · `IStepBroker` | plans from `AdapterDescriptor`, layered adapter → source → pipeline → step, frozen into `runs.frozen` |
| `Runs.*` vocabulary | statuses, triggers, reasons, item states, priorities |

- Owns: `scfd.schedules.next_due_at` and the automatic `scfd.schedules.is_enabled=false`, `scfd.pipelines.failures_since`
  and `auto_off_*`, `scfd.runs`, `scfd.work_item` (the frontier), lane backoff and resource usage attribution, and the operator's reading pace (`scfd.host_state.min_delay_ms`, `IRunBroker.SetReadingPaceAsync`:
  1000–60000 ms per resolved host; it returns the source's health from `Sources/`). An adapter may declare a
  `SourceUrl` and matching `HostKey` separately from the source identity; without them the source URL names the host.
- Rules: claim by `(host_key, lane)` with `FOR NO KEY UPDATE SKIP LOCKED` from two pools (the shared pool takes one running item per
  run and per lane; the parallel pool takes up to a run's own `parallel` items); leases, never boot-time interrupts; fenced result
  writes; no transaction spans network I/O; `UNIQUE (pipeline_id, type, scheduled_for)` makes scheduling idempotent.
- A challenge, block or rate limit stays the item's outcome: its lane backs off, and the item waits for the lane, never
  for another route.
- Eligibility: a host schedules, claims and starts work only for sources in `EligibleContentSources`, which its own startup
  sync publishes after commit (empty until then). `RunScheduler` and `WorkClaimer` filter `p.content_source_id=ANY(@eligible)`
  before `LIMIT`, queued items and expired leases alike; `RunPlanner.QueueAsync` refuses another source with a `Conflict`, so a
  manual start does too. A skipped source keeps its due times, leases, retry counts and run status for the hosts that loaded it.
  Delivery, search, tagging and extraction of stored posts are not gated.
- Adapters register in code (`AddScfdWebBroker<TAdapter,TReader>`); named-source brokers come from `sources/`, registered by
  `Scfd.Api`.

## Reader binding

Which reader serves a source is stated once, where the reader is registered, and never follows from the order of registration.

- a `SourceReaderBinding` names the reader and one source key, or, for a shared reader, one read method:
  `AddScfdWebBroker<TAdapter,TReader>(contentSourceKey)`, `AddScfdWebBroker<TAdapter,TReader>(readMethod)`, or for the three
  generic web readers `BindGenericReaders(readMethods)`. A reader without a binding serves nothing, the generic ones too
- `SourceReaders` is the one table of them, and every caller asks it (`Of(source)`): the scheduler, run planning, the stages,
  the startup sync, the console's reads and the image rules. A source takes the reader that names its key; without one, the
  shared reader of its read method that can read it (`CanServe`). One reader serves every operation of a source
- a source two readers are bound to, or none, or whose own reader cannot read it, has no reader: no run is planned for it
- the start refuses what the table cannot answer. Each failure starts with the source's key, and event `2103` names that key and
  the code. `SourceReaderRules` checks the declared sources at the `Composition` stage, before Files and any SQL; the last three rows
  are checked with the pipeline plans, since what a reader supports can depend on the stored settings

| Code | Refused |
|---|---|
| `DuplicateReader` | two readers are bound to one source |
| `ForeignReader` | a reader is bound to a source no loaded package declares |
| `UnreadableSource` | the bound reader cannot read the source's address, platform or read method |
| `DuplicateStep` | two brokers run one step of the source's reader |
| `NoAdapter` | a plan declares operations of a source no reader is bound to |
| `UnsupportedOperation` | a plan declares an operation the source's reader has no steps for |
| `MissingStep` | a plan declares an operation with a step no broker runs, unless the step is optional |

- a declared source without a plan and without a reader starts: it is stored and read, and collects nothing
- a pipeline made outside a plan is not checked: its run meets a step without a broker (§ Claims and completion)

## Execution

- `AddScfdEngine` registers `IRunBroker` and `ScfdEngine`; `AddScfdWorker` explicitly starts the polling worker.
- `ScfdEngine` is the facade the worker, the host verbs and the tests call; each member delegates to an internal collaborator, all scoped:
  - `RunScheduler`: `QueueDueAsync`, the savepoint per due schedule row and the retry of a row that threw
  - `WorkClaimer`: `ClaimAsync` from the shared or parallel pool, and the ending of an item it does not claim
  - `WorkExecutor`: `ExecuteAsync`, the step, the extraction and the saved-capture processing, then the traced completion
  - `WorkCompletion`: the fenced result write in one transaction, the run's limits, the lane backoff and the rate-limit resume
  - `HostUnpauser`: `UnpauseHostAsync`, the operator's lift of a host's pause
- two claim pools, both under the same row locks and lane pause checks: the shared pool claims for runs whose frozen stage has no
  `parallel` or `parallel` 1, one running item per run and per host lane, counting only those runs' items on the lane; the
  parallel pool claims for runs with `parallel` above 1, while the run has fewer running items than its `parallel`, whatever else runs
  on the lane. The worker is a dispatcher: one shared slot, plus `Scfd:Worker:ParallelSlots` (default 16, 1–64) slots
  for parallel claims, each claim a task in its own scope; it claims again when a claim ends or the poll interval passes
- a run's stage settings are frozen with it: `walkType`, `gapMs` and `parallel` read from `frozen.stage`, and a run that sets a gap
  or parallel fetches freezes `pace` into its work items' plan, which the fetch lane reads (`Capabilities/capabilities.md`)
- a Post Preview Capture run's walk: `resume` reads from its cursor under the pipeline's request, byte and time budgets, with
  no page or item budget; `full` and `new` clear the cursor rows, start at the entry page and drop the pipeline's request
  budget (the byte and time budgets and the engine's own request ceiling still apply), so a `full` run ends `exhausted` at
  the last page; `new` also stops paging at the first catalog page that saved no new listing (`pending` for the first time,
  or reset to `pending` by a changed fingerprint)
- a Post FollowUp Capture run takes at most its `BatchSize` pending listings (1–500); the pipeline's item limit and request budget
  cut none of them, since one listing's page can hold several captures
- the scheduler holds one transaction advisory lock, advances each stored due time past now and coalesces downtime
- interval/adaptive-minimum and five/six-field cron schedules use their IANA time zone and optional daily window
- each run freezes its source, pipeline, adapter and steps; query parameters are applied before work is queued
- a run of a planned pipeline also freezes the target's `selection`, read from `scfd.pipelines.plan` under the queue's
  row lock; a pipeline no plan declared and a run stored before the member have none, and a later plan changes no queued
  run
- work is claimed under row locks with a unique owner and an expiry; a dead worker's expired claim can be reclaimed
- network and extraction run outside transactions; completion locks the run and validates the current claim before writes
- a completion commits its captures, observations, sightings, counters and state together or not at all: a claim that dies
  leaves nothing stored, and the claim after it counts the page once. Negative checks deduplicate by run
- item limits apply across multi-item pages; frontier, request, byte, page and runtime limits stop remaining work
- `maxPages` bounds the pages a run whose plan reads listings admits, listing and detail pages alike; admitted pages
  finish within the other budgets and the run ends `page_limit`; a refresh or staged Post FollowUp Capture counts listing pages only
- request/byte budgets are evaluated at step boundaries; one fetch includes robots and redirect transport attempts, and a step that
  threw or ran out of time counts what its observed answers cost (`StepSignal.Requests`)
- the request budget also holds inside a step: a claim learns how many requests its run has left (`WorkClaim.RequestsLeft`, one kept
  back for each other item under way), the reader hands it on (`IStepContext.RequestsLeft`, `FetchRequest.MaxRequests`), and the
  fetch stops before the `robots.txt`, page or redirect that would pass it. What was sent is counted, the robots it read are kept,
  and the run ends `request_limit` as at a step boundary: its item is `blocked`, no failure of the run, the listing, the link or the
  lane, and the next run reads the page. A page that takes all of a run's requests after the run before left it unread too needs more
  than any run may send: it fails `fetch_timeout`, so it moves back in its queue and the run counts toward the auto-off
- three things still pass a budget: a step's bytes, since a reply's size is known only once it is read; a parallel run, by what its
  items under way send beyond one request each; and a provider's own client (`AcquireRequestAsync`), whose requests count
  when its step ends
- a result that comes after its claim lost the lease, or after its run ended, saves nothing and ends nothing, but its requests, bytes
  and price are added to the run and to `scfd.resource_usage`, once however often it is delivered. A model's answer reports a price and
  no request: its late row holds 0 requests and the price
- so the report of a run that ended can still gain requests, bytes and price, past its budget too, while its status, reason, end
  time, items and counters of saved work stay. No run ends twice and `PipelineAutoOff` judges none twice; the run feed, which sends
  every write of a run, repeats the status the run already had
- a run with parallel fetches has no more items under way than requests left, one at least, since the end of a run throws away
  what is still being read
- a result fetched while its run reached its request, byte or time limit is stored first; the run then ends with that reason
  and nothing the page queued runs. A run at its item limit stores nothing more; a follow-up listing whose page the item limit
  cut counts as captured
- cancellation fences running claims; a late result cannot overwrite cancellation or a replacement owner's result
- `HostPauseRules` (`sources/Collection`) says which failures pause the lane, as it says it for the fetch. A refusal pauses its lane
  and normally ends the run. An HTTP or network error pauses it for the wait it names, which is the fetch's own pause of the host.
  A robots rule, or a status that rejects one request's form, ends its item alone and the run goes on
- a run that a refusal or a limit ends blocks its other items and closes their open attempts as `interrupted`
- an opt-in serial capture keeps the same work item and cursor on a rate limit for up to three resumptions per page
- a resumable capture's run audit records the retry boundary, and cancellation still blocks the queued page
- a run's steps (`IRunBroker.GetAllStepsAsync`) are summed from the operations of all its attempts on each read, nothing
  stored beside them; an operation an ended attempt left open counts as interrupted and ends with it, as the audit
  reads it
- a step's trace (`StepTrace`) is written as it works: the begin of an operation carries the end of the one before it, and an
  end goes alone when it failed, or before a wait for the host's turn or for the completion's locks. A capture processor may
  wait between its operations, so each of its ends goes alone
- the duration budget counts the time in which at least one of the run's claims worked, at most a lease per claim; waiting for a
  busy lane or a paused host does not count
- what ends a run: its page and item limits, except that a Post Preview Capture run has neither and stops at its request, byte or
  time budget or at the last page; an item is claimed at most `MaxAttemptsPerItem` times for one lease each, a host's pause ends
  (after 64 x `RefusalBackoff` at most, or its Retry-After) and its next start comes (its pace, at most a day for a `Crawl-delay`)
- a lane's items are claimed by priority, then `due_at`, then id, whatever run they belong to. No adapter sets a priority and
  `due_at` is when the item was queued, so the pages a run queues later wait behind what a newer run queued before them
- `PostgresRunRepository.FinishAsync` alone says how a run ends, whether its work ran out or a limit or a refusal ended it:
  `failed` when an item failed and the run has no result, else `partial` when an item failed or something ended it early, else
  `completed`. A run that captures (`capture`, `post_follow_up_capture`, `sweep`, `link`, `intake`) needs a saved item, changed or
  not, since the listing it read is no result; any other run needs one finished item. The reason stays beside the status, so 49
  unreadable ads and a reached page limit read `failed` with `page_limit`
- a lane's pause doubles with each refusal in a row (`RefusalBackoff` × 2^n, n capped at 6); a successful network step on
  the lane resets the count, so the next refusal backs off from the first step. An error that pauses the lane
  counts too. A read that only met the host's running pause waits that pause out: it adds nothing to the count and keeps the
  lane's last challenge. So does a page that another run on the lane asked for before the refusal and that arrives during the pause:
  it resets nothing and marks no recovery
- `ScfdEngine.UnpauseHostAsync` (the `pipelines unpause-host` verb) is the one write that lowers a pause: under the scheduler
  lock and the host's fetch lock it clears `host_lane.paused_until` and `consecutive_failures` (every lane, or one) and the
  host's `host_state` pause, Retry-After and reason, keeps `last_challenge_type`, and returns the old values
- `PipelineAutoOff` turns a pipeline's capture, check, refresh, Post Preview Capture and Post FollowUp Capture schedules off after `AutoOffAfter` failed
  runs in a row (a pipeline's `auto_off_after` wins; 0 never): the count is read from `scfd.runs`, never stored, as the leading
  `failed` verdicts of `RunSqlConstants.Verdict` (`skip` for `completed no_items`, cancelled and still-active runs, and a `partial`
  run with nothing saved and no failed step; `reset` for anything saved, any other `completed` run, and a run with a result as
  `FinishAsync` means it. A follow-up run that a limit ended after it only found ads gone resets too, since no step of it
  failed; one refused after a gone ad ends `failed` and counts. A preview run that saved listings resets the count, refused
  or not; catalog pages that saved none do not reset one a refusal ended. A capture run's catalog pages are no result: a
  host that refuses every detail and a reader that reads none both count) among runs queued at or after `failures_since`;
  completion only reports its run's verdict, and the check runs after its commit (`AfterFailedRunAsync`, under the scheduler
  lock) or, for a run that failed at queue time, in the scheduler's own transaction; turning a row back on clears the record
  and sets `failures_since`; a row whose stage is disabled collects nothing, so it stays as it was saved
- a page result's follow-up targets are admitted in groups: details with no link yet, listings and other
  targets, known details not read within the run's schedule interval (6 h with none), known details read since; each
  group keeps page order except the stale one, which goes least recently read first -- a page-limited run reaches new
  items before it re-reads known ones, and its stale items take turns
- a schedule's `last_queued_at` moves only when its slot inserted a run; a slot that finds the pipeline's run still
  active passes without a stamp
- known-link checks use their next-check time and preserve each link's external identity, including JSON-LD fragment IDs
- the pipelines of a source share its links: a check or refresh leaves out a link that another active pipeline's queued or running
  check item holds. It reads past the links outside its pipeline's scope, and past an address too long to queue, until its
  limit is filled, so neither uses it up
- a paused pipeline's run holds nothing back: not a link, not a listing its follow-up reserved, not a reading its processing
  run reserved. Another pipeline's run takes what it held, but not what a worker is reading for it at that moment, until that item
  ends or its lease runs out. The item under way finishes and is saved, and an operator sees the paused pipeline's run gain that
  one result, while the other pipeline's run leaves it out (`no_items` when nothing else was due)
- a check that could not read its link moves the link's next check on by 6 h, doubled for each failure in a row (`link_schedule.fail_count`)
  up to 48 h, and is no check: `check_count`, the missing count and the run's `unchanged` stay; an observation resets the count
- a page found gone is evidence on the link the source holds for it, whatever kind of run read it: the link of the listing it was
  read for, else the one with its external key; without such a link nothing is recorded
- `ContentSourceRunPagesTests` fixture: five runs share each queue time, so ties fall within a pipeline as well as across them;
  every seventh run failed, every eleventh stopped partway, at its page limit (no attention) or its request budget (attention)
- `StageTuningTests` fixtures: one shared pool holds one source per site and its ads
  - two runs are two pipelines over the one catalog, the second scoped to its entry page, and the second queues the five ads
    the first left
  - the gapped and the parallel run are two pipelines over the one catalog, the second scoped to its entry page, that queue
    two ads each; the plain run reads a second site
- full-sweep absence inference, adaptive cadence tuning and retention maintenance past the capture body scrub (`Posts/posts.md`) are outside this slice

## Repositories

The engine's SQL sits in static repositories that take the caller's connection and transaction. The caller decides what to
write, takes the locks in order and commits.

| Repository | Statements over |
|---|---|
| `PostgresWorkItemRepository` (`.Claim.cs` holds the claim) | `work_item` and `step_attempts`: claim, lease, queueing, result, run audit, run steps |
| `PostgresRunRepository` | `runs` and `resource_usage`, the run reads, and the ending or cancelling of a run |
| `PostgresPipelineRepository` (`.Schedules.cs`) | a pipeline's row lock, run state and auto-off record, and `schedules` |
| `PostgresHostRepository` | `host_lane` and `host_state` |
| `PostgresDiscoveryRepository` | `discoveries`, `discovery_scopes` and `catalog_pages` |
| `PostgresProcessingRepository` | `processing_results` and the readings due one |
| `Posts/PostgresLinkRepository` | the links and link schedules the engine reads to plan, claim and complete |

- a write that spans tables in one round trip sits with the row it is about: a claim and a result with the work item, the end
  of a run with the run
- outside them: the SQL fragments several reads share (`RunSqlConstants`) and the advisory locks (`Persistence/AdvisoryLocks`)

## Scheduling

- a transaction that holds an advisory lock opens no second connection, since its waiters can empty the pool (`PoolOfOneTests`)
- a write gives its connection back by leaving the scope that opened it, never by `CloseAsync`: a transaction disposed after
  the close rolls back the transaction of whoever took the connection next (`ConnectionScopeTests`)
- lock order, for a transaction that takes more than one of them: the scheduler lock, the posts lock, the pipeline rows by id. The
  engine locks a row `FOR NO KEY UPDATE`, which waits for no foreign-key lock. An import, a finished item and any other insert that
  names a pipeline holds one until its commit, and so does a run that ends, on its pipeline and its schedule row. So a tick, which
  locks the due schedule rows and one pipeline row after another in due order, waits for none of them, and the scheduler lock
  keeps the other writers of several rows apart from it (`PipelineLockOrderTests`)
- a completion that may write posts (every type but Post Content Processing) takes the posts lock before anything else, then
  its run, its item, the listings of a results page by their keys, the host's lane and the rows that name its pipeline. It holds
  the posts lock until it commits, and nothing that holds a run, an item, a listing or a lane takes that lock. A write of another
  URL takes the pipeline row's full lock (`scope_key` is in a unique constraint) under the posts lock, so it waits for a
  completion or the completion for it, never both
- an operator's update that moves a pipeline and lists a check, like the plan's sync, makes the source's links checkable before the
  row takes its full lock: a processing result holds its link and then names the pipeline
- `IPipelineScheduleService.TurnOnAsync` is a product setup's one write to a stored pipeline, Ocharo's `instagramHourly` aside: under the scheduler lock it turns on the
  asked capture and check rows as they are stored then, never one an operator turned off (`turned_off_at`), a manual one, capture
  beside a live stage, or any row of a pipeline that went off automatically (`ScheduleSwitchRules`). It clears the row's next
  slot, starts the failed-run count again and adds an asked row the pipeline lacks; it writes no name, scope, limit or cadence
- `IPipelineScheduleService.ChangeAsync` is `pipelines schedule`'s one write to a capture, check or refresh row: under the same lock
  it reads the row, applies the asked switch and cadence and writes that row alone, so what another writer saves meanwhile stays.
  A row it leaves off gets `turned_off_at` (`Registration/registration.md`)
- a startup stage seed writes only a row without stage settings that no operator turned off
- each due schedule row works under its own savepoint: a row that throws rolls back alone, is logged and tried again after
  `FailedScheduleRetry` (`PipelineConstants.MinInterval`); a bad cron or time zone disables the row (core's cron
  parser throws `Cronos.CronFormatException`); a pipeline turned off this tick queues nothing more; a tick counts only the runs it created
- a slot that already had its run returns that run as it stands: an ended run gets no more work
- a scheduled Post FollowUp Capture or Post Content Processing slot with nothing due queues no run and passes without a
  stamp, so a 15 s cadence does not fill a pipeline's run lists with `no_items` runs; a manual start, and a check or
  refresh slot with no due link, records a `no_items` run
- a full or new walk and a Post FollowUp Capture batch end by their own measure: the pipeline's request budget is dropped, and
  a batch's item limit too; the engine's own defaults still bound both
- a stage with its own gap or parallel fetches freezes `pace` into the plan, so work already queued keeps the pace it was queued with
- page admission runs under the run's row lock and counts the whole frontier, queued work included
- a target outside the pipeline's scope, or with an address over `RunPlanner.MaxAddressLength` (2,500 bytes), is skipped, never cut:
  no item, listing or catalog page is stored for it and `discovered` leaves it out, so the `save-discoveries` operation of a preview
  shows it as input without output
- follow-up admission: inside the stale group never-read details go first and page order breaks a tie; one set-based query reads
  the links of all detail targets of a result; `RecentReadWindow` is the cadence of the run's own schedule row (the capture row
  when it has none), else `DefaultRecentRead` (6 h); a suspect or gone link counts as known but never recently read; links are
  found by `url_key`, the hash of the normalized URL as `ModulePostBroker` makes it, so any form of an address matches

## Claims and completion

- a network item is claimed only when its host's `next_allowed_at` is at most `SourceFetchOptions.MaximumStartWait` away (half the fetch
  timeout, 30 s by default), the wait at which the fetch itself refuses a start; until then it stays queued and holds no worker slot
- the shared pool's one item per run and per lane and a run's `parallel` hold across worker processes: the claim's snapshot
  misses a claim another process committed a moment before, so once the item's run and lane are locked a second read
  counts the running items again (`ReadSpentAsync`). An item that no longer fits stays queued and the claim looks for the next one
  (`TwoWorkerTests`). The host's pace holds by itself: every request takes its host's turn under the fetch
  host lock, so two starts stay a gap apart whoever holds the items
- a `FetchTimeout` with `IsDeferred` says the page was never asked for (`sources/Collection/README.md` § Fetching): the item goes back to
  the queue, due after that wait, and the run stays `running`. It is no failed item or page of the run, no failed detail fetch, no failed check and
  no refusal of the lane, and it does not count toward `MaxAttemptsPerItem`; its attempt row keeps the outcome, the reason and the
  retry time. Claims that pass the check together still meet such refusals: one of them takes the start, the others wait again.
  A processor says the same of a reading whose model was never asked, as `rental-terms@2` does when it waited a third of the
  step for room under the AI spend limit, which leaves the model the rest: the reading stays its run's and is asked about
  5 minutes later.
  A `FetchTimeout` without it is a failed read, also when the host's `robots.txt` was asked for and did not answer; a `RetryAfter`
  it names puts off the listing's next detail read
- a claim first reads the pool's runs that can work now and the open lanes that hold work, and stops when there is none of either:
  every lane is paused or busy, or no run sets parallel fetches. It then takes the first item that fits in the order of
  `ix_work_item_open`, only among those runs and lanes. `enable_sort` is off for that statement alone, since the planner would
  otherwise read and sort the whole queue
- a claim fails, in its own transaction, an item already claimed `MaxAttemptsPerItem` (5) times, gated rate-limit resumes, refused starts
  and steps without a broker aside, or whose frozen run or plan no longer reads, then claims the next due item (at most 20 items ended without a claim per call); the
  stored message names the exception's type and JSON path only, as its text may quote the post. A `parallel` that is no small whole
  number counts as 1 in the claim's SQL, so it too fails its item alone
- the failed item's target is then released as after a failed read: a catalog page is finished, a discovery counts a failed attempt, a
  link's next check moves on. That is a second transaction on the claim's connection, after the failure committed: under the lane's lock
  it deadlocks with a page that lists the same ad. A worker that dies between the two leaves the target for a later run
- a claim ends an item as done, without a request, when its page was read since it was queued: a check whose link was checked after
  that (`link_schedule.last_checked_at` past `work_item.created_at`), or a Post FollowUp Capture whose listing is no longer its run's.
  A resumed pipeline's run meets both; the item's attempt says which. A processing item whose reading another run took is claimed, finds
  no reading of its own and makes no model call
- a source that is not `active` holds its runs, started or not, until it is again; an operator pauses its pipelines
- completion locks the run before its claim, as cancellation does, and reads the time after the posts lock and the run lock, so
  a result whose run was cancelled, or whose claim expired while it waited for either, only counts what it cost (§ Execution)
- an item whose step has no broker on this host goes back to the queue: during a deployment an older release may claim what a newer
  one queued. A host that has the broker may take it after 30 s (`WorkExecutor.BrokerRetry`), one that has not after a minute, since
  the host that put it back asks again the moment it is due and would keep it from the other. It is no failed item or page, no failed
  detail fetch and no failed check, its attempts do not count toward `MaxAttemptsPerItem`, and the run stays `running`. The item fails
  `capability_unavailable` once the run's duration limit has passed since its first claim that found no broker, counted anew after
  a claim that found one; the run's own age does not count, since a run may wait hours for its host
- the posts lock gives a transaction no id, so completions and saves take their ids in the order of the lock: the order in which
  the delivery log reads their events
- `RandomWriteEngineTests` makes random writes from three hosts, one at a time and at once, and reads `EngineRules` after them: what
  this page promises about the stored rows, as SQL. `SCFD_RANDOM_ENGINE=8` plays 8 times as many seeds, each 8 times as long
- `DayOfTwoHostsTests` plays one scheduled day with the workers of one host and of two: both leave the same rows
- each capture of a page is saved under a savepoint of its own. One the post store refuses, or whose data PostgreSQL rejects
  (SQLSTATE class 22 or 23, or 54000, a key too long for its index), rolls back alone: the page's other captures, their links and
  its next targets are kept, the run's `failed` counts it and the item and the run get the store's message or the SQLSTATE.
  The item still ends `done`, so the refused capture is not read again until a later run reads that page; a follow-up listing
  whose page held it counts as captured. A run that saved something ends `partial`, not `failed`. The message of the attempt's save
  operation counts the refused captures and names the first ten, each by its address, or its key without one, and the refusal's
  kind: the store's error type or the SQLSTATE
- when every capture of an item is refused, or the refusal is outside the captures, the completion rolls back; a fresh
  owner-fenced completion fails the item with the store's message or the SQLSTATE and finishes the run as usual, so the claim
  does not wait out its lease; any other store error keeps the lease, and the item is claimed again
- the message of a run, an attempt and an operation is a declared text with its key and arguments beside it (`StoredSentence`,
  `StoredOperation`), so the API can say it in the reader's language ([errors](../../Abstractions/Errors/errors.md#sentences-a-run-keeps))
- `StoredText` removes U+0000, which PostgreSQL stores in neither text nor jsonb, where captures, listings, payloads, processing
  results and messages enter the store, so no source handles it
- the engine's logs name an exception by its type, with the SQLSTATE of a PostgreSQL error (`ExceptionNames.NameOf`), never by its
  text; a failed step or worker tick adds the stack trace and the types inside it (`EngineExceptions.TraceOf`), again without text
- a loop that fails on each pass (worker ticks, the listener, the broadcaster, the asset worker, source pipelines) writes the
  first failure of a streak, each new failure name and one line a minute (`FailureStreak`), then one recovery line with the count
- one claim runs inside one log scope holding `RunId` and `WorkItemId`; not every event repeats both in its message, and the
  console sink shows no scope
- the worker waits `PollInterval` or until a running claim ends, whichever comes first: a run's own completion locks its run row
  and the claim query skips locked rows, so a full wait would leave the slots idle; a finished claim is dropped first so
  `Task.WhenAny` cannot return at once; with no parallel run only the shared slot works; a failed scheduler tick rolls back only
  its own queueing; a stopped host waits for its claims to see the cancellation, and the lease recovers a claim cut short
- `PipelineAutoOff`: the threshold is 0 to `MaxAfter` (1000), set by `SetAfterAsync`, which writes only that value and never turns a
  schedule on or off or restarts the count; nothing is written inside a run's completion transaction; a throw from the check
  after a commit is logged by the worker and the next failed run checks again
- `UnpauseHostAsync` takes the host's fetch lock first (`PostgresFetchHostRepository`'s key), then the scheduler lock: waiting on
  a fetch in flight holds no scheduler lock, no code holding the fetch lease takes the scheduler lock so the order cannot
  deadlock, and a long fetch (one without a pace of its own is sent under the lease) delays only this call, which has no command
  timeout for that wait; a host with no pause still has stale
  values cleared, and `HostUnpause.WasPaused` tells the two apart; a host's own failure count stays

## Discovery

- `discovery_scopes.section_url` is the walk's entry that last listed the ad under the pipeline; a follow-up's item takes it
- the wait after the nth failed detail fetch in a row is `FirstDetailRetry` (5 min) x 2^(n-1), capped at `MaxDetailRetry` (24 h),
  or longer when the host asked for a Retry-After; the `DetailAttemptLimit`th (8th) failure in a row parks the discovery, and its
  next detail time is infinity
- a parked discovery is due again only when its fingerprint changes; it keeps its attempt count, so one more failure parks it
  again; a capture or a gone finding resets the count; a listing that changed meanwhile goes back to pending, due now, with its
  count, since the fetch read an older revision
- a host that refuses (challenge, waiting room, block, rate limit) says nothing about the listing: it keeps its state and count and is
  due again at once, behind the others already due, or after the host's Retry-After; a page that robots rules, a restriction or a login
  keeps out of reach counts as a failure
- a refusal is the listing's own, and a failed attempt like any other, when the lane read another listing's own page since it last
  refused this one: `host_lane.recovered_at`, set by the first detail page read after a refusal, is later than
  `discoveries.refused_at`. A results page or a check that answers does not count, since a host may serve its catalog and refuse
  every ad. So an ad that always answers 403 beside others that are read is parked after 9 fetches, its first refusal counting
  nothing; a host that refuses every ad parks none, and neither is an ad parked that is alone on its host. The lane still pauses
  for each refusal
- a listing found gone is read again once `GoneDetailRetry` (24 h) has passed and a catalog still lists it; sightings before that
  change nothing, and each new gone finding starts the wait again
- the fingerprint changes on a new URL, a later source modification time, or other native fields; a listing is new when first saved
  `pending` or put back to `pending` by a changed fingerprint or the wait after a gone finding, never otherwise
- a catalog page is finished when it is read, found gone, answers something that cannot be read, or is kept out of reach by robots
  rules, a restriction or a login; a host that refuses (as above) or a network failure keeps it, so the next run starts there
- a Post Preview Capture run seeds the cursor's unfinished pages, or the entry page when none is left; with restart it clears
  every cursor row of the pipeline first, as a full or new walk does on every run; a page result's listings go first, so a walk that
  stops at a page with nothing new knows it before it queues the next page
- a Post FollowUp Capture run seeds the pending and failed discoveries whose next detail time has come, earliest first;
  `HasAnyDueAsync` asks the same. A discovery is left to the queued, running or paused run that reserved it while that run's pipeline
  is active

## Run reads

- a keyset page of a source's runs reads `@take` rows plus one that marks a next page; each pipeline reads its own newest runs
  through `ix_runs_pipeline_keyset`, so a page costs at most `@take` rows per pipeline whatever the history's length
- a ranged page and its count read `finished_at` in `[from, to)` through `ix_runs_pipeline_finished`, either end may be null; the
  activity grid buckets its days by `finished_at`, so an active run drops out
- attention is failed, interrupted, or partial for a reason other than the page or item limit: `RunSqlConstants` states
  `RunAttention.IsMatch` in SQL, and a `RunBrokerConformance` case ties the two
- the host rows: `PostgresHostRepository` holds the pause, the lane backoff and the reading pace, `PostgresFetchHostRepository` the
  fetch lease over the same rows; a host's row is shared by every source on it, and the write of a run's work items creates it
  the same way
- a pipeline pause by the operator changes no row when refused; a resume needs its source active and on
- a run's sections are grouped from `work_item.section_url`, the listing each item was queued for, so no table repeats the items;
  the item carries it and not the attempt, since a listing none of whose items was claimed has no attempt
- the read of one run (`GetAsync`, and the answers of start and cancel) fills `RunModel.Sections`; list reads leave it null, as does
  a run with no listing recorded: a check, a refresh, processing, or one moved from a store that did not record it
- a section is `pending` while its run is active and an item of it is open; else `notReached` when none of its items was claimed,
  `refused` when none was read and one was refused, `stopped` when one is unread, a walk ended early or the listing's own address
  answered 404 or 410, else `read`; a section that is not read carries the run's completion reason and an outcome: `gone` for such an
  address, else that of its latest refusal or, with none, of its latest unread item. The run of a gone listing still ends `completed`
  `exhausted`, and an ad or a later page that is gone leaves its listing `read`
- an item's category row is joined only where its listing is the run's own (`runs.frozen.sectionUrl`), the one the pipeline's
  selection names; a follow-up's ad from a listing the pipeline was moved from keeps the address alone
- the audit answer carries each attempt's `sectionUrl`, `categoryId` and `observedCategoryPath`: the last is the path the ad's own
  page named (a structured node's `sourceFields.fields.categoryPath`, today only OLX's), kept as published and resolved to no row;
  it never replaces what was asked for, and a row stored without either gets none from a current address

## Run feed

- Migration `010-runs` puts a row trigger on `scfd.runs` (`AFTER INSERT OR UPDATE`) whose function calls `pg_notify('scfd_run_changed', …)` with `runId`, `pipelineId`,
  `contentSourceId` and `status`. The trigger changes no data, and Postgres delivers the notification only when the writing
  transaction commits, so a rollback sends nothing. Run counters live on the same row, so progress rides on the same channel.
- `IRunChangeFeed.SubscribeAsync` (Module-public, not in the contract) streams `RunChange` (`RunId`, `PipelineId`, `ContentSourceId`,
  `Status` as `RunStatus`, `IsResync`). It subscribes at the call, not at the first read, into a bounded buffer of
  `ScfdRunChangeFeedOptions.SubscriberCapacity` (256) that drops its oldest change and lives until the enumeration ends or the token passed
  to `SubscribeAsync` is cancelled (a caller that never enumerates cancels it). A subscriber whose buffer dropped a change reads one
  `RunChange.Resync` before its next change, so an overflow is never silent.
- `PostgresRunChangeFeed` is a handler of core's `PostgresNotificationListenerBackgroundService` and runs one of its own on the
  module's store, since the host's shared listener is on the host's database. The listener holds one `LISTEN` connection per process
  with a 30 s keepalive. When the connection fails it logs a warning, waits `ReconnectDelay` (2 s, on the host's `TimeProvider`) and
  listens again. Every `LISTEN`, the first included, emits one `RunChange.Resync` to the subscribers there before any later change,
  since a run written before it was announced to no one. `AddScfdRunChangeFeed()` registers the feed and starts it with the host;
  only a host that serves the hub calls it. The feed's ready task completes at the first `LISTEN`.
- Hosting's `ScfdHub` (`/hubs/scfd`) and `RunChangeBroadcaster` send the feed to every connected console, since any caller allowed to connect may read every run over REST. A run's first change in a 500 ms
  window goes out at once as `RunChanged`; its later changes in that window coalesce to the latest, which goes out when the window closes
  and counts as that run's first send of the next window. A resync (the listener reconnected, a subscriber overflowed, or the broadcaster
  restarted) clears what was gathered and goes out first as `RunsResync`, once per window. The window and the restart wait run on the host's
  `TimeProvider`, so a test advances them. A message is a hint; the console reads the run over REST.
- The hub is authenticated like `/api`: the console reaches it with its BFF session cookie, or a service client sets the
  `X-Api-Key` header on the WebSocket. A key never travels in the URL query, and the host reads none from it.
  The console's Vite dev proxy forwards `/api` and `/hubs`, sockets included, and adds no key.

## Stage reads and processing

- an import source (`ContentSourceImportConstants.IsImport`, the path `/import`) takes submitted listings and queues no run of any kind
- a section can run a stage when its source is readable and its pipeline active, the adapter plans the stage's steps and discovery
  has a published catalog for it; the stage list and the source summary share the check
- a section counts its Post FollowUp Capture items as `Pending` (the queued ones) and `Failed` (the failed ones, the parked included)
- a section is resolved by its source key and section url; a startup seed never touches a pipeline whose schedules were turned off
  automatically, and a row turned back on starts the failed-run count again and clears the turn-off record
- a processing result is stored under the key the processor, model route and prompt version make; `FindReusableAsync` returns a done
  result of another capture of the same link under that key with the same `descriptionHash`, none on a host without the store
- a reading is due when it is the current one of an in-scope link (the pipeline's scope and the stage's filters) with no result under
  the stage's key, or a retryable attempt whose wait is over, and no queued, running or paused run of an active pipeline holds it
- `automatic` preflight (a schedule queued the work or is being enabled): a model processor needs `ModelProcessingModeType.Auto`; a
  run started by hand needs a mode other than `Off`
