# Tagging/

Layer 1 `post-tags` (wod-ws `ideas/scfd-entity-model.md` build plan step A): every post's title and text get AI
tags subscriptions and later steps rely on — subject type, IAB domains, open English topics and a few routing fields.

| Implements | Over |
|---|---|
| `IPostTagsBroker` (this lane's own seam: run, backfill, report, the worker's tick) · `IEvalSubjectSource` for `scfd:post:{id}@{revision}`, resolving `post-tags`, `extract-event` and `extract-listing` inputs | the shared AI contract `WoD.Sdk.Beta.Be.Ai.Abstractions` (`IAiRunner`, `IPromptsBroker`, `IInferencesBroker`); the Posts lane's resolve and the Delivery lane's `post.changed` append |

- Owns: `scfd.taxonomy_nodes` (011), `scfd.post_tags` and `scfd.post_work` (012).
- Taxonomy: IAB Tech Lab Content Taxonomy 3.1 (CC BY 3.0) — its 34 subject domains and their 623 descendants, keyed by
  our slug path (`style-fashion/womens-fashion`), English labels; `Events`, `Genres` and `Sensitive Topics` stay out.
  The seed was generated once from the 3.1 TSV; neither the TSV nor the script is committed. Our own nodes join
  as `extension` rows.
- Queue: a post write whose title or text has no `done` answer queues `post-tags` in `scfd.post_work`, inside the
  write's transaction — only when `Scfd:Processing:Tags:Enabled` is set, the host composes the AI module, and every
  source supplying the title and text is in `auto` mode (`PostgresPostTagsRepository.AutoSql`; a source the instance's catalog turned off counts as not `auto`). A waiting row takes
  the newer content and starts its attempts over. `post-tags backfill` queues stored posts the same way. A re-run's row (Reprocessing lane) carries `run_id` and `is_explicit`; an explicit row (named posts,
  listed sources, `run --post`) also runs under `manual`. The worker reads the strictest mode (`ModeSql`: `off` when no source supplies the title and text or any is off by its mode or
  the catalog, `manual` when any is manual, else `auto`) when it claims a row; a row that no longer applies (post gone,
  merged, empty, or its mode refuses it) is dropped, but one re-queued for newer content stays with its lease released
  (`DropAsync`).
- Re-run cascade: a done answer for a row with a run compares what extraction reads (subject type, domains, about,
  timeframe, English title) before and after, and queues extraction forced, with the run, when it changed and the demand
  wants the pair, or when the run asked for the tagged type's use case (over sources, for a pair the demand wants) (`ModulePostBroker.QueueRerunExtractionAsync`).
- Section-implied tags: when every source supplying the title and text comes from a section that declares
  `ContentSourceSectionDefinition.ImpliedTags` (OLX apartments, houses and daily rent, and the Joymee and BirBir apartment rentals), the post's resolve writes the rule tags in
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
  version, English title or topics, and `timeframe` `evergreen`, as a listing is a standing offer.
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
  and `unavailable` (no runner, use case or prompt; a provider without key) store the status, write no tags and retry
  after `RetryDelay` × attempts, capped at a day.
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
