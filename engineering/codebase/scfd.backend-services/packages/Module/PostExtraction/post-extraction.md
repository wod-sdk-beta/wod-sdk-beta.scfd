# PostExtraction/

Layer 2 extraction (wod-ws `ideas/scfd-entity-model.md` build plan step B): a post whose done `post-tags` answer
matches a wanted (subject type, domain) pair gets its fields parsed into one canonical shape per subject type, with a
verbatim quote behind every date, price and rental term. The subject layer (step C) reads the stored answers; the post
takes only an `extract-event` answer's format, as its `formatType`, an estimated date and, when its type is unset, the
type `event`.

| Implements | Over |
|---|---|
| `IPostExtractionBroker` (run, backfill, report, the worker's tick) · `IPostExtractionDemand` (the demand gate: the configured list plus each active selector subscription's (subject type × domain) pairs) | the shared AI contract `WoD.Sdk.Beta.Be.Ai.Abstractions` (`IAiRunner`, `IPromptsBroker`, `IInferencesBroker`); the Tagging lane's done answers, subject read and content hash; the Posts lane's queue hook |

- Owns: `scfd.post_extractions` and the `extract-event` / `extract-listing` kinds of `scfd.post_work` (013).
- Demand: `Scfd:Processing:Extraction:Wanted` lists `{ subjectType, domain }` pairs (`event` + `style-fashion`,
  `listing` + `real-estate`). A post qualifies when its done tags have the pair's subject type and any node at or under
  the key (`style-fashion/womens-fashion` is under `style-fashion`; `style-fashion-x` is not). A host that composes the
  selectors registers the Delivery lane's `SelectorPostExtractionDemand` in place of `ConfiguredPostExtractionDemand`: it
  adds each active selector's (subject type × domain) pairs, its required subject types or both, crossed with its domain
  includes, and the configured list keeps serving pairs no selector names. The selector, not this lane, decides what a
  subscription receives (`subscription-selectors.md`). A host registers its own `IPostExtractionDemand` before
  `AddScfdPostExtraction`; a pair the post's tags do not match never queues it (`PostExtractionDemand.Match`).
- Queue: the Posts lane queues in the write's transaction — after a done tags answer about the current content, and on
  any resolve whose content already has done tags — keyed by the same title-and-text hash, so the tag-only revision
  queues nothing and a changed text queues again once its new tags are done. The price is not in the hash: a price that
  changes alone queues `extract-listing` over its done answer (`ReadContentUpdateAsync`). `extract backfill` queues stored posts for
  pairs added later. Automatic queueing needs every source supplying the title and text in `auto` mode; an explicit row
  (named posts, listed sources, `run --post` tags) also serves `manual`. The worker re-checks the post, its hash, its tags, the mode and
  the demand before each call; a re-run's row (`run_id`) skips the demand and needs only tags of the use case's subject
  type. `QueueAsync` queues nothing for content that has a done answer or a source refusing the row, and a waiting row takes newer
  content; `force` (a re-run, a repriced listing) queues over a done answer and re-arms the row for the same content, even one a
  worker holds, since the claim's fence keeps the re-armed row (`../Tagging/tagging.md` § Claim and settle);
  `runId` marks the row with its re-run, and a row keeps its run and explicit mark when automatic work takes it over. A done
  answer passes its run to the subject queue. The worker removes a claimed row whose post is gone, merged or opted out, whose
  content moved on or that nobody wants; the last it decides under the row's lock, which a selector's change takes for each row it
  asks for, so a row asked for at that moment is kept or queued again. The claim, the lease renewed before each row, the settle and the wait of a failed or
  throwing row are the shared queue's (`PostgresPostWorkRepository`). `BackfillAsync` re-arms a waiting row unless a
  worker holds it.
- Call: use case `extract-event` or `extract-listing`, versioned, `KeepOutputs` true, the code-owned schema
  (`PostExtractionDefinitions`, the listing types in `ListingAnswer.cs`); variables `title`, `text` (cut to
  `MaxTextChars`), `sourceCategory`, `language`, `dates`, `place`, `prices`, `postedAt`, and the tags `subjectType`,
  `domains`, `about`, `timeframe`, `titleEn`; `extract-event` adds `eventFormats`, and `extract-listing` adds `attributes`,
  `section` and `seller` (`PostExtractionContent.VariablesFor`, `PostExtractionDefinitions.VariablesOf`): `attributes` (an
  ad's attribute lines) comes from OLX, Joymee and Hata ads only and `seller` (the site's own account type) from OLX and
  Joymee ads only, each empty for any other post, while `section` names the section's catalog key, else the pipeline's
  name, for any source (`PostSections`). Routes
  come from `Scfd:Processing:Extraction:Models`, default `anthropic/claude-haiku-5-5`; `PromptVersions` pins a
  version per use case. `AddScfdPostExtraction` falls `Models` back to `PostExtractionConstants.DefaultModel`; a host that
  filters routes adds its own post-configuration after it. `PostSections` reads the catalog of the post's source adapter and
  falls back to the pipeline's name in a host without the adapters or the module's database context; two addresses name one
  section on the same host without `www.`, the same path and query, a trailing slash aside (`IsSameSection`).
- Scrub: `title` and `text` pass `../Tagging/PhoneScrub` first (a phone becomes `[phone]`), as do the attribute lines;
  the quote corpus is built from the scrubbed text, so a quote can never hold a number the prompt did not. The listing
  schema has no field for a name, phone or contact. `extract-listing` is at version 2 of its schema, replaced in place
  under the same use case key: the `extract prompt` verb refreshes a stored older code schema (the SQL checks
  of `016-post-processing` and `017-subjects` name the key).
- Normalizing: `PostExtractionDefinitions.Parse` runs `AnswerNormalizer`, SCFD's rules over the generic
  [answer repair](../../../to-extract/ai/packages/Abstractions/README.md#answer-repair), before the strict read, so a model
  value the schema lacks no longer discards the answer. A value outside an enum becomes `unsure` (else `unknown`, else `null`
  for a nullable field) with a flag `{field: json path, reason: "value outside the list", proposed}`; a list drops the
  item and removes duplicates; case and `-` `_` space variants map without a flag; an unknown property is removed with
  a flag. A wrong JSON type, a missing field and a required enum with no fallback (`occurrences[].precisionLevel`) still
  reject the answer. A listing `minimumStay` claim whose duration has no positive numeric count turns the term `unknown` with a
  flag. The flags join the answer's `flags` and pass `PostExtractionValidation` like the model's.
  `post-tags` uses the same normalizer (`../Tagging/tagging.md`); `rental-terms@2` keeps its strict read.
- Evidence: a quote must appear verbatim, on whole tokens, in the title or the part of the text the model read
  (`RentalTermEvidence.Quoted`); a rental term may also quote an ad's attribute line (`ExtractionCorpus.TermSource`:
  the visible title and text, a record separator (`U+001E`) no quote holds, then the attribute lines, so a quote never spans the two); a price's quote must also state its amount. A failing date, price or registration date
  is dropped, and a failing rental term turns `unknown` (`RentalTermEvidence.CheckTerms`, and
  `RentalTermEvidence.CheckListingTerms` for the listing's own types, `commission` included); each gets a flag. The rest
  of the answer stays. `RentalTermEvidence` and the rental-term types are shared with `rental-terms@2` in
  `sources/Module/Marketplace/`, which keeps rejecting a whole answer. The quote corpus is the scrubbed title, a line break and the scrubbed text, then the
  `prices`, `dates` and `place` renders the prompt received. An occurrence's `starts` and `ends` must be an ISO date at its precision
  (`yyyy`, `yyyy-MM`, `yyyy-MM-dd`, or `yyyy-MM-ddTHH:mm` with optional seconds).
- Field rules: an unsure pick always carries a flag; `fashion` stays only for a primary domain under `style-fashion`;
  `rentalTerms` only for a `rent` offer whose primary domain is under `real-estate`; changes only on an `update`, with
  `status` added when the relation names a new status; free text is clipped, and a phone, email, handle or messenger link
  is removed with a `contacts` flag; the listing author keeps its type only; the listing's unit and building facts sit in
  `item` (an area above the total is dropped, a floor above the floors is flagged), and every closed list drops an
  unknown value with a flag. A landmark keeps its name and type only with a quote; a listing's numbers are clamped to what a
  listing can hold. A text holds a contact when it has an email, a handle, a messenger link or a phone of 9 or more digits
  (`PostExtractionValidation.HasContact`); `Scrub` replaces each with `…` in a text a person reads whole, where `Text` drops the
  whole value instead.
- Outcomes: `done` stores the answer and clears the queue row; `failed` (refused, schemaInvalid, provider errors, an
  answer of the wrong shape: a wrong JSON type or a missing field) and `unavailable` (no runner, use case or prompt; a
  provider without key; a spent budget) store the status, no answer, and retry after `RetryDelay` × attempts, capped at a
  day. A failure never replaces a done answer, and neither does an answer that read an older revision: what is not stored
  delivers nothing and queues no subject. From its 12th attempt a row that fails in a way that may have been charged is
  parked (`not_before` is `infinity`): it stays with its error until a change of the post, a re-run or a backfill queues
  it again; a host that cannot ask and a provider that was not reached keep retrying and count six attempts at most. An answer of the wrong shape
  that the AI runner returns from its log is asked
  for anew in the same attempt, one paid answer per route and wait. After `MaxInvalidAnswers` (3) invalid, empty or refused
  answers to one text under one prompt version only the routes with none of them are asked; with none left the row settles
  and nothing asks again until the text, the price of a listing, the prompt version or the model changes to one that has not
  had its answers, or an operator re-runs it (`../Tagging/tagging.md`, the cap on invalid answers).
- Listing delivery: a done `extract-listing` answer about the current content also goes to the subscriptions that hold the
  post as `post.extracted` with `extras.listingAi` (`ListingAiExtras`: schema, prompt version, model, cost, revision, answer,
  flags), through the Posts lane's write; a failed or unavailable answer delivers nothing. `model` is `{provider}/{model}`; the event is named `:ai{promptVersion}:{model}`
  within its post revision, plus `:r{revision}` when the answer read an earlier one, so a re-run by another prompt version
  or model is its own event and a replay of the same one is not.
  The record carries the wait's
  `CostMicroUsd` for that, the sum of every route it paid (zero for a cached answer alone); the table does not store it.
- Section-implied route: a post whose tags a section implied (`Tagging/tagging.md`) has its rule tags in the write, so the
  Posts lane queues this lane's use case in the same transaction, in `auto` mode, without a `post-tags` answer.
- Subjects: a done answer queues the post's `subject-resolve` row in the same transaction while `Scfd:Subjects:Enabled`
  is set (`PostExtractionGate.IsResolvingSubjects`); the Subjects lane (`../Subjects/subjects.md`) reads the answer, never this lane.
- Write-back: the answer is stored through the Posts lane (`ModulePostBroker.WriteExtractionAsync`), which resolves the
  post again in the same transaction for a done `extract-event` answer about the current content. The resolve overlays
  `PostExtractionOverlay`: the first occurrence as an `estimated` start (and end) when the readers state none — a stated
  date always wins — and the format as `PostEnvelope.FormatType`, unless it is `unsure`. An unset post type becomes `event` when the answer names the post's event and has an occurrence. A changed post is a new revision
  with `post.changed`.
