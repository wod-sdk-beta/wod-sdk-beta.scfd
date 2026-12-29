# WoD.Sdk.Beta.Be.Scfd.Testing

The SCFD test kit. A fake that stamps time takes the `IUtcClock` it stamps with:

- `FakeRegistrationBroker` — an in-memory `IRegistrationBroker` for a consumer's unit tests; it passes the conformance
  suite, `IssuedSecrets` keeps every key it minted and `CaptureProcessorKeys` names the processors the host registers
  beside the default one, none at first.
- `RegistrationBrokerConformance` — the registry's suite: derive a test class, supply the broker, its `IUtcClock` and
  `SetNextDueAsync`, and every rule of the contract runs against that implementation. Cases make their own tenants and
  sources, so a shared store is fine; the one pool is reused when it exists.
- `FakePostBroker` and `FakeDeliveryBroker` — captures, provenance, merges and pull delivery over the same registry fake.
- `PostDeliveryBrokerConformance` — runs the shared post/delivery contract against the module, HTTP clients and fakes;
  each host under test registers its `TagQuietFilter`.
- `DeliveryVerdictConformance` — who found a post and which writes judge it again: selector pipeline refs, checks,
  unmerges and late finders. A derived class also stores a finished run of a pipeline (`AddRunAsync`).
- `FakeRunBroker` and `RunBrokerConformance` — queue controls and reading paces without source network calls, and the
  shared run contract, the newest runs of several pipelines or all of them included.
- `FakeContentSourceOverviewBroker` and `ContentSourceOverviewBrokerConformance` — the console's Sources reads over the other fakes,
  by the module's rules; `FakeRegistrationBroker.SetNextDue` stands in for the scheduler's due times.
- `FakeSubjectsBroker` and `SubjectsBrokerConformance` — the subject reads and change feed over the registry and post
  fakes; `Seed(SubjectSeed)` stands in for resolution and `Append` adds a change event of the test's own.
- `SourceAdapterConformance` and `CaptureProcessorConformance` (`Testing.Steps`) — the engine's step seams: derive a
  class and supply the adapter, the host's step brokers and sample sources it serves (or the registered processors).
  The cases are the rules the engine enforces at run time (the adapter can read its samples and no other has its key,
  unique pattern-valid step keys, defined work kinds, plans
  naming declared steps, a valid source address and host key, an Enumerate step behind a preview plan and a required
  Detail step behind a follow-up plan, a stable `Describe`, the default processor, processor keys that fit the stage
  setting) plus two guards against silent shadowing: one broker per declared step and unique processor keys. They do
  not call a processor, so a processor's `CanServe` and configuration validation stay unchecked. No network, no store;
  a case a subclass must skip is overridden with `[Fact(Skip = "reason")]`.

The fakes live in the `Testing.Registration`, `Testing.Posts`, `Testing.Delivery`, `Testing.Runs`, `Testing.Sources` and
`Testing.Subjects` namespaces. A fake post broker's `RegisterRun` method supplies a run reference when a consumer tests
run-attributed ingest.

## Declarations and seeds

- `IContentSourceDeclarer` seeds publishers and sources as the startup sync, their only production writer, writes them;
  no contract member or route registers one, so each implementation reaches its own store — the module's tests call the
  sync's publisher and source services and make the source eligible on their host, the client's tests do the same
  through the in-process service host, and `FakeRegistrationBroker` implements it.
- `DeclareContentPublisherAsync` of a held key takes the new name, description and logo, and answers `Conflict` for a
  name another key holds in any case. Neither implementation runs the sync's composition rules, which refuse blank or
  long values first.
- `DeclareContentSourceAsync` starts a new source with the settings its registration states; a held key takes the new
  name and read method and keeps its settings. It answers `Conflict` for a publisher no code declared, a taken address
  or a held key with another platform, address or publisher.
- `ContentSourceKeys.PublisherKey` keeps lowercase letters and digits joined by single underscores, cut to the key limit,
  and throws `InvalidOperationException` when none is left; `SourceKey` is that key, an underscore and `source`, cut to
  the source key limit.
- `PublisherIdAsync` and `PublisherKeyAsync` return the same publisher for the same key; they throw
  `InvalidOperationException` when nothing is left to declare with or the declaration fails.
- `ContentSourceSpecs.Web` is `https://{host}/`, keyed by `ContentSourceKeys` from the host; `Telegram` is
  `https://t.me/{channel}`, read as a page, the `tg:` prefix optional; `Instagram` is `https://www.instagram.com/{account}/`,
  read through the API; `Platform` covers X, Facebook, WhatsApp, YouTube, Threads and TikTok at the platform's exact
  address, read by the one method its type allows, a leading `@` optional.
- `SubjectSeed` appends the change events resolution appends for a new subject: `subject.created`, then
  `occurrence.added` or `occurrence.predicted` per occurrence, earliest first.
- `ProcessedAnswerSeed` holds the answers the `post-tags` pass and extraction leave about the post's current title and
  text; `SubjectType` is `event`, `listing`, `none` or `unsure`, none for an answer that is not done.
- A store writes `ProcessedExtractionSeed.Event` in the answer's own shape and each `Evidence` quote into the matching
  field: `occurrences[i]` and `prices[i]` as an item's `evidence`, `price` as the listing price's, `registration.opens`
  and `.deadline` as an evidenced date, `rentalTerms.{term}` as a term with a claim per quote.

## Fakes

- `FakeRegistrationBroker.SeedContentSource` replaces a stored source, for a pause or a model mode that no call sets.
- `FakeRegistrationBroker` refuses a cron it cannot read and keeps a schedule row's due time until an update changes when
  the row runs; whether a readable cron ever falls due is the module's alone to judge.
- `FakeRunBroker` seeds history as a worker would have left it — finished, failed or partial, at its own queue times;
  its host health shows only the pace and the source's refused runs, as its hosts never pause or fail. `SeedAttempts`
  sets the attempts a run's steps are summed from.
- `FakeDeliveryBroker` runs channels over one pipeline and selectors over Layer 1 tags and sources, by the module's rules.
- A channel revision: a passing revision goes out; a held post keeps its lifecycle events; its first failing revision goes
  out once as `post.unmatched` and later failing ones wait for a pass; an undecided filter keeps state changes only.
- A selector event's pull carries a top-level `context`, the merged context of the refs that matched.
- The delivery log's state of a post is whether it holds any event of it, whether its newest content event is
  `post.unmatched` and whether the post's state differs from its newest event's.
- A selector judges a revision's envelope and links in the post's order, each with its source's publisher; the context
  link it prefers is the one that supplied the post's title.
- The registry check of a normalized selector needs every source ref to name a publisher, source or pipeline; taxonomy
  keys are the module's alone to check, so no case refuses an unknown domain key.
- `FakeDeliveryBroker.ReadScope` runs under the post store's lock, where nothing can await; the registry fake answers
  from memory, so its reads complete at once.
- `FakeSubscriptionPreviewBroker` counts with the module's own `SubscriptionPreviewRules`, over the fake post store and
  registry: a post's context link is the title's link when the selector's sources admit it, else the first admitted one.
  It extracts nothing, so every matched event and listing is `unextracted`.
- `FakeSubjectsBroker` search scores by shared words of the name and aliases, where the module uses trigram similarity;
  both keep a hit at 0.35 or more.
- `FakeContentSourceOverviewBroker` has no adapters, so it stands in the module's generic ones: Post FollowUp Capture runs
  on the page, structured, site, feed and link families, discovery on a whole-site section (its sitemap catalog),
  processing everywhere; a section runs a stage when its source is readable and its pipeline active.
- `SeedHostPause` (on `FakeRunBroker`, forwarded by the overview fake) shows only while the pause lasts, in the host list
  and in the health of every source on the host; `SeedHostFailures` shows the failures in the overview and summary of every
  source on the host, and 0 clears them.
- `SeedPending` stands in for the discovery index: the summary's Post FollowUp Capture stage reports the queued items as
  pending and the failed ones as failed.
- Stages come from the source's runs, newest queued first, as the module does; the summary's sections and the overview's
  state share them; daily counts run over the summary's window and leave a day with nothing out.
- The earliest first-seen link of a post names the section that found it first; a post saved without a run counts for the
  source's only section, and for none when the source has several.

## Suite rules

- Registry: a Post FollowUp Capture row runs every 15 seconds with its batch, gap and parallel fetches, a Post Preview
  Capture row walks its catalog and paces its requests; both read back as saved, while a Post FollowUp Capture every
  14 seconds and a Post Preview Capture every 15 seconds are refused.
- Registry: a whole-site pipeline reads back with its rows; an address is refused, never rewritten, and stores nothing.
- Registry: a content source files under the publisher its specification's key names, whatever its handle; the key alone
  resolves it, so a key no declared publisher holds is refused and the refusal names it, and none is derived from a handle.
- Registry: declaring a held key again updates the name and read method and keeps the status, the model mode and the
  pipelines; a publisher declared again keeps its row and takes the new words, with a new file for a changed logo.
- Registry: an update keeps a schedule row's next due time unless it changes when the row runs.
- Registry: `isAiAllowed` reads true unless the processing mode is off; the older switch maps to auto or off.
- Runs: an import source, one at `/import`, starts no run.
- Runs: a store gives each seeded run its own schedule slot; at most one run per pipeline and kind is queued, running or
  paused.
- Runs: queue times shared within or across pipelines follow the run id, so a token's round trip neither skips nor
  repeats one; counts cover the whole history per pipeline, a pipeline without runs included, whatever the filters.
- Runs: the attention filter is checked for every status and completion reason, so a store's own predicate never drifts
  from the contract's.
- Runs: a range keeps the runs by the finish time the activity grid counts its days by — a run queued the evening before
  counts on the day it finished, an active run on none; pages, totals and filters apply inside it; a range whose
  `from` is not before its `to` is refused.
- Selectors: the suite covers what a selector delivers, the verdict each event carries, the change window on the same
  cursor and the state machine; posts carry their Layer 1 tags in the capture's envelope, as a stored answer writes them,
  and the keys the cases use are active nodes of the module's taxonomy.
- Selectors: `IsKeepingTheGivenUpdatedBy` is off for the client, as the HTTP route names the changer from the calling
  key; the over-long changer case then asserts nothing, as xunit v2 has no runtime skip.
- Selectors: a backfill takes the posts that carry the type and a domain at or under it; later such posts arrive as
  `post.new` with the verdict, the selector version and the subscription's context; a post not yet tagged sends nothing,
  and the revision that brings its tags arrives as `post.new`, not `post.changed`.
- Selectors: the beauty rule holds a post whose most specific node sits under an `except`, unless a topic term matches;
  deleting that topic sends the post away once, and restoring it brings it back as `post.changed`.
- Selectors: a source ref names a publisher, a source or a section; an exclude wins over an include; each post is judged
  per link; the contexts of the include refs that matched render as the payload's `context`, later levels winning.
- Selectors: changing a selector re-judges the window on the subscription's cursor — a held post that no longer matches
  leaves as `post.unmatched`, a newly matching post enters as `post.new`, an untagged post counts as pending; leaving and
  returning at one revision writes three events with three item ids, the change's version keeping each distinct.
- Selectors: creation refuses a pipeline or filter beside the selector, a missing, malformed or taken name, a bad rule or
  source ref and an unknown tenant; a change refuses a window reaching back over `SelectorRules.MaxWindowDays` or
  starting in the future, a bad rule, a publisher, source or pipeline that does not exist and a channel subscription;
  an unknown subscription is not found, an archived one refuses any change, and nothing is written.
- Selectors: a subscription moves between active and suspended and stops delivering while it is not active; archived is
  final, frees the name and refuses a selector change.
- Selectors: a capture helper's higher revision is a later, different capture of the same link; no tags leave it untagged.
- Delivery: after a held post's filter-rejecting re-extraction, further failing revisions are withheld and the
  revision that passes again arrives as `post.changed`.
- Delivery: a gone post comes back live on a newer capture, its link relisted, and the log carries each state the link
  passed through; a capture no newer keeps it gone, even with other content.
- Preview: the suite counts what a selector would match over a window of the pool's posts per verdict, source and
  clause before a subscription holds it, and the matched events and listings no operator asks to extract; near misses are the
  refused posts one relaxation would admit; it refuses a
  window over a year or in the future, a sample count out of range and a malformed selector.
- Subjects: the suite covers an event searched with its years, its occurrences by year, a year's posts across sources
  page by page, the calendar with the predicted run and the change feed's opaque cursor, over the instance's one pool;
  an old cursor replays and the last one stays put.
- Subjects: two subjects are seeded — Visa Fashion Week (2023 and 2024 held, 2025 scheduled, 2026 predicted; five posts
  from two sources, one of 2022 about no occurrence) and Samarkand Craft Fair (2025, one post); the feed case seeds a bare
  marker subject first, to find the feed's head.
- Subjects: the feed's end alone is not its head — the module holds a committed change back while an older write is open
  in any database of its PostgreSQL server, such as a parallel suite's — so the marker is read until it shows and the
  feed ends, and a case reading from the returned cursor sees only its own changes.
- Sources: the hooks `SeedAnswersAsync`, `PauseHostAsync`, `RefuseRunAsync`, `SetNextDueAsync` and `SeedDetailsBacklogAsync`
  write into the implementation's store as the passes, a refusal, the scheduler and the discovery index would; an
  answer is about the post's current title and text; a form that cannot do one leaves its case reading nothing.
- Sources: a host paused by a refusal keeps its source needing attention with a run queued behind the pause, which
  waits for the pause to end; a scheduled stage, however late, leaves its source healthy, and the console's header shows
  the lateness.
- Sources: a later cancelled run is the last Post FollowUp Capture but not a successful one; a later successful discovery
  or processing run moves neither; a completed run that found no new post still covered the source's pending posts.
- Sources: with no run active, a stage whose newest finished run failed makes its source need attention, as the summary's
  danger `stageFailed` item does, even when a later run of another stage succeeded; a cancelled stage run does not, and a
  later success of the failed stage clears it; the failed run also counts among the runs needing attention.
- Sources: a refusal's danger drops out once a later Post FollowUp Capture succeeds; the refused stage's own failure stays.
- Sources: the Post FollowUp Capture stage keeps queued and failed details apart, and while it has no completed or
  partial run the backlog warning counts both.
- Sources: a summary lists a whole-site section's three stages and a listing section's two, without discovery; a paused
  section drops out; a queued run is its stage's active run.
- Sources: a posts list also carries each post's stated start and its first image's source URL.
- Sources: the processed read also carries each post's domains and extraction summary; a filter key outside the general
  set is ignored and echoed; the count is the unfiltered list's total — the non-merged posts with a completed tags answer.
- Sources: the details read carries the quotes behind a post's extracted dates, prices, registration and rental terms; a
  post another source holds, one not tagged yet and an unknown post or source are not found.
- Sources: a cursor continues the same source and filters below the first page; an unknown source is not found.
- Sources: the daily activity leaves out a run before the window and a day with nothing.

```bash
dotnet add package WoD.Sdk.Beta.Be.Scfd.Testing --prerelease
```

## Step conformance notes

- the engine finds a step's broker by the adapter's key, so two registered adapters with one key would mix their steps; the suite fails that. Which source an adapter serves is its [binding](../Module/Engine/engine.md#reader-binding), not the suite's subject
- the engine runs the one broker registered for an adapter's key and step key (`WorkExecutor`); with none the run is unavailable, and several stop the start
- the engine starts a Post Preview Capture run from an Enumerate step and runs a Post Follow-Up Capture through a non-optional Detail step, so a plan the adapter offers must name them
- the descriptor's source address and host key must give a request origin before a run starts (`ContentSourceAddress.Resolve`); the suite reports why one does not
- the engine freezes one description and later readers describe the source again, so two `Describe` calls must agree on each step's key, role, optionality, lane and requirements, the source address, the host key and the plans
- the host resolves a processor by its key and takes the last one registered (`CaptureProcessors.Resolve`) while the console lists the first (`PublicLabels`), so a repeated key silently shadows a processor
- a stage setting holds a processor key of at most 100 characters, so a longer key can never be selected
- the suites call no processor, so they check neither a processor's `CanServe` nor its configuration validation, and touch no network and no store
- a subclass that must skip a case overrides it with `[Fact(Skip = "reason")]`
