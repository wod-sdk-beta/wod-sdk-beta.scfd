# Tagging/

Layer 1 `post-tags` (wod-ws `ideas/scfd-entity-model.md` build plan step A): every post's title and text get AI
tags subscriptions and later steps rely on — subject type, IAB domains, open English topics and a few routing fields.

| Implements | Over |
|---|---|
| `IPostTagsBroker` (this lane's own seam: run, backfill, report, the worker's tick) · `IEvalSubjectSource` for `scfd:post:{id}@{revision}`, resolving `post-tags`, `extract-event` and `extract-listing` inputs | the shared AI contract `WoD.Sdk.Beta.Be.Ai.Abstractions` (`IAiRunner`, `IPromptsBroker`, `IInferencesBroker`); the Posts lane's resolve and the Delivery lane's `post.changed` append |

- Owns: `scfd.taxonomy_nodes` and `scfd.taxonomy_node_labels` (015), `scfd.post_tags` and `scfd.post_work` (016).
- Taxonomy: IAB Tech Lab Content Taxonomy 3.1 (CC BY 3.0) — its 34 subject domains and their 623 descendants, keyed by
  our slug path (`style-fashion/womens-fashion`), English labels; `Events`, `Genres` and `Sensitive Topics` stay out.
  The seed was generated once from the 3.1 TSV; neither the TSV nor the script is committed. Our own nodes join
  as `extension` rows. `taxonomy_node_labels` holds each label in other languages for the console; the prompt reads the
  English one of the node alone, so a translation changes neither its text nor its hash (`TaxonomyPromptTests`).
- Queue: a post write whose title or text has no `done` answer queues `post-tags` in `scfd.post_work`, inside the
  write's transaction — only when `Scfd:Processing:Tags:Enabled` is set, the host composes the AI module, and every
  source supplying the title and text is in `auto` mode (`PostgresPostTagsRepository.AutoSql`; a source the instance's catalog turned off counts as not `auto`). A waiting row takes
  the newer content and starts its attempts over. `post-tags backfill` queues stored posts the same way. A re-run's row (Reprocessing lane) carries `run_id` and `is_explicit`; an explicit row (named posts,
  listed sources, `run --post`) also runs under `manual`. The worker reads the strictest mode (`ModeSql`: `off` when no source supplies the title and text or any is off by its mode or
  the catalog, `manual` when any is manual, else `auto`) when it claims a row; a row that no longer applies (post gone,
  merged, empty, its mode refuses it, or nobody named it and its text went back to one with a done answer) is dropped.
- Claim and settle (`PostgresPostWorkRepository`, shared by `post-tags`, `extract-event`, `extract-listing` and
  `subject-resolve`): a claim takes due rows under a lease and returns each row's lease owner and `queued_at`; the two fence
  every later write of that claim.
  - a claim reads each kind's oldest rows from `ix_post_work_due` and keeps the oldest of them all; a backfill queues a whole
    table at one instant, and one statement over several kinds sorted all of it for each claim
  - every queue statement moves `queued_at` on when it takes over a row a worker may hold, so a row re-queued meanwhile
    survives the older claim's settle, with its lease released; a row another worker claimed is not touched
  - a statement over many stored posts (a backfill, a selector's queueing after its commit, a re-run) finds them without a
    lock and queues them under the posts lock, only while each has the text it was found with (`QueueMissingAsync`, 1,000 a
    transaction): an older text never takes the place of the one a write queued meanwhile, and no two writers take the rows
    of several posts in two orders
  - a settle with no retry time removes the row; with one it sets `not_before` and `last_error`
  - the row settles by its claim, not by the text the worker read: a post edited after the row was queued still settles it
  - before each row the tags and extraction workers renew its lease (`RenewAsync`), so a batch may outlive the lease it was
    claimed with; a row lost to another worker or queued again is skipped before anything is paid
  - an operator's direct call (`run`) has no claim: it settles the waiting row of the same content and leaves a row a worker holds
- Lease: 10 minutes by default, renewed before each row and before each further route of a wait (`ModelRoutes`), so it must
  outlast one route only, whatever the number of routes. A worker that lost the row by then asks no further route.
  - a host refuses to start with a lease shorter than its longest route's call (`SharedAiConfiguration.ValidateLease`)
  - one route takes at most 183 s at the AI module's defaults: 60 s × 3 attempts and 3 s of waits between them
  - a wait asks each route once, so it takes at most 183 s × routes: 366 s on two and 549 s on three
- A row that throws (a store error, such as an answer PostgreSQL refuses) waits as a failed answer does, with the
  exception's type name as `last_error`. The log line names the type and SQLSTATE only, since a store error's text may
  quote the post. A failure that
  brought no answer (provider, budget, store) has no cap: at a day's wait the row returns daily until it succeeds or is dropped.
- Invalid answers have a cap (`InvalidAnswerLimit`, both passes), counted per text and prompt version over the models in use.
  Below `MaxInvalidAnswers` (3) every route is asked; from there on only the routes with no invalid answer to the text, so one that
  was down still gets its turn. With none left the row settles, and the stored answer keeps its `failed` status and reason.
  - the count is the AI module's inference log, not `attempts`, which also counts outages: the post's logged attempts under the use
    case, the routes configured now and their prompt version whose outcome is `schemaInvalid` or `refused` (the model would refuse
    the same text again), that brought an empty or unreadable answer (`invalidResponse`), or whose answer the pass's own parse
    refuses. Eval runs stay out
  - a switch to another model gives the text its own attempts under the same prompt version; a switch back finds the first
    model's count as it was
  - it covers every revision that holds the same title and text (`scfd.post_revisions.content_hash`, `ListSameContentRevisionsAsync`;
    for a listing's extraction also the same prices, `prices_hash`), so a changed text has its own count and a text that comes
    back keeps the one it had
  - a row an operator asked for counts from the request: its re-run's `created_at`, or the done tags a direct `run` stored; its
    `queued_at` moves with every new text
  - a save, a backfill or a selector queues a failed text again, and a worker may die between an answer and its write: the
    worker counts the log before it asks and settles such a row unpaid. A row whose answers were never stored leaves no `failed` answer
  - an operator's direct call always asks every route
  - one text costs at most `MaxInvalidAnswers` + routes − 1 invalid answers: past the cap each other route brings one at most
- Re-run cascade: a done answer for a row with a run compares what extraction reads (subject type, domains, about,
  timeframe, English title) before and after, and queues extraction forced, with the run, when it changed and the demand
  wants the pair, or when the run asked for the tagged type's use case (over sources, for a pair the demand wants) (`ModulePostBroker.QueueRerunExtractionAsync`).
- Section-implied tags: when every source supplying the title and text comes from a section that declares
  `ContentSourceSectionDefinition.ImpliedTags` (the OLX sections and the listing sections of BirBir, Etagi, Hata, Immo,
  Joymee, Realt24, Realting, SalomUy and Uybor), the post's resolve writes the rule tags in
  the same write (`ModulePostBroker.WriteImpliedTagsAsync` over `ImpliedTagResolver`): a `scfd.post_tags` row with
  `prompt_hash` `rule:section-implied@1`, no model and no inference, read back as tier `Rules`, version `Rule`
  (`StoredPostTags.Rule`), and queues no `post-tags` call. No extra revision. A worker that claims a
  `post-tags` row for such a post (a backfill) writes them and drops the row (`ApplyImpliedTagsAsync`); an explicit row still
  calls the model, whose done answer replaces the rule row. `CountAsync` (`report`) counts model rows only. A selector reads the
  rule tags as it reads the model's (`SelectorRules.IsAnswerTag`: tier `SmallModel` or `Rules`).
- Section resolution (`ImpliedTagResolver`): a link's section is the pipeline of the run that made its newest capture, matched
  to the adapter's `IContentSourceSectionCatalog` by address as `PostSections` does; a link with no run, an address no section
  names or a section implying nothing leaves the post to the model. The tags apply only when every link supplying the title
  and text declares them with one subject type; the nodes are the sections' nodes, first link first. A declaration naming a
  subject type no use case serves, or a node the taxonomy lacks or has switched off, is ignored. The row has no model, prompt
  version, English title or topics, and `timeframeType` `evergreen`, as a listing is a standing offer.
- Loop guard: `content_hash` is the SHA-256 of title and text only, so the tag-only revision the write-back creates
  keeps its hash, finds its own `done` answer and queues nothing.
- Call: use case `post-tags`, versioned, `KeepOutputs` true, the code-owned schema (`PostTagsDefinition.OutputSchema`);
  variables `title`, `text` (cut to `MaxTextChars`), `sourceCategory`, `language`, `dates`, `place`, `postedAt`
  (`yyyy-MM-dd` or `unknown`) and `taxonomy` (`key — label` lines in key order, for the system template so provider
  caching holds). Routes come from `Scfd:Processing:Tags:Models`, default `anthropic/claude-haiku-5-5`.
- Validation: an unknown node becomes a `domains` flag carrying the proposed value, never a stored node; one known node
  is primary; topics become English slugs or a `topics` flag; an `unsure` pick always carries a flag. Before this,
  `PostTagsDefinition.Parse` runs the PostExtraction lane's `AnswerNormalizer`: an enum value the schema lacks becomes
  `unsure` with a flag, an unknown property is removed with a flag, a wrong JSON type still fails the answer.
- Outcomes: `done` stores the answer and resolves the post again; `failed` (refused, schemaInvalid, provider errors)
  and `unavailable` (no runner, use case or prompt; a provider without key; a spent budget) store the status, write no tags
  and retry after `RetryDelay` × attempts, capped at a day (`PostgresPostWorkRepository.RetryDelayAfter`). From its 12th
  attempt a row that fails in a way that may have been charged is parked until the text changes or a re-run or backfill
  queues it again; a host that cannot ask keeps retrying and counts six attempts at most. The AI runner
  answers a repeated input from its log, so an answer from there that the parse refuses (`answerInvalid`) is asked for anew
  in the same attempt, on its own route: one paid answer per route and wait (`ModelRoutes`), up to the cap above. The run's
  `CostMicroUsd` is the sum of every route the wait paid.
- Write-back: the post's resolve overlays the stored answer on every resolve — `base` is derived from the readings each time,
  so a later capture keeps the tags until a new answer replaces them — tags tier `SmallModel`, keys `type:{subjectType}`
  (none for `unsure`), `domain:{node}` with the primary first plus each ancestor (a tier-1 tag filter matches a post tagged
  deeper), `topic:{slug}`, `timeframe:{value}` (none on a rule's tags), version `post-tags@{promptVersion}`, score =
  confidence — and `extras.postTags.titleEn`. Mapped tags keep their own tiers. A changed `base` raises the revision and
  appends `post.changed`; identical tags write nothing.
- Stored answers read: the resolve reads the done tags for the post's current content, else the newest, and the done
  `extract-event` answer for the same content as those tags; only an identified, dated event about the current content can
  supply a missing post kind (`PostgresPostTagsRepository.ReadStoredAnswersAsync`).
- No verdict: the overlay writes the tags and nothing that judges them. Relevance is each subscriber's call from the
  tags (`engineering/development/post-tags.md` § No relevance verdict); the event kind is the PostExtraction lane's
  overlay (`PostEnvelope.FormatType`).
- Comparison: this lane compares nothing with a delivery filter; the Delivery lane's `subscriptions diff` does
  (`ISubscriptionOperationsBroker.DiffAsync`, `engineering/development/subscription-selectors.md` § Diff).
