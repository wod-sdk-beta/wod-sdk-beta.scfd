# Posts/

The post store resolves one post from the links that show it. `IPostBroker` exposes capture writes, observations,
container-scoped reads, merge and unmerge; `AddScfdPosts()` registers the PostgreSQL implementation.

| Implements | Over |
|---|---|
| link upsert by `(content_source_id, external_key)`, dedup tiers 0–2, `ResolvePost`, merge and undo (`move_link`), the link state machine and the post rollup | `Readers.Capture`, `Extraction.PostEnvelope`, `Steps.LinkObservation`; states `Posts.LinkStatus`, `Posts.PostStatus`, roles `Posts.LinkRoleType` |

- Owns: `scfd.posts`, `scfd.post_texts` (trigram GIN on `match_text`), `scfd.post_links`,
  `scfd.link_schedule`, `scfd.link_readings`, `scfd.link_events`, `scfd.link_check_log`, `scfd.captures`
  writes (monthly partitions; `scfd.ensure_capture_partitions` creates months ahead), `scfd.post_revisions`
  writes.
- Rules: a capture row only on a content-hash change; the post is derived from readings and the stored `post-tags`
  answer (`Tagging/`), never patched; only a
  completed run over a complete enumeration infers `suspect`; unverifiable links abstain.
- Emits, in the same transaction: `post.new`, `post.changed`, `link.state` rows through the Delivery lane's log; a
  resolve queues `post-tags` for a title and text with no done answer (`scfd.post_work`), and a done tags answer
  queues the `extract-event` or `extract-listing` its demand wants (`PostExtraction/`).
- a post whose title and text come only from sections that imply tags gets them in its first write (`ImpliedTagResolver`,
  `Tagging/tagging.md`) and queues `extract-listing` directly; a done `extract-listing` answer about the current content raises
  `post.extracted` on the subscriptions that hold the post (`WriteExtractionAsync`), with no revision of its own
- capture writes and subscription backfills share a container advisory transaction lock; a content projection's
  SHA-256 controls capture creation, so replaying a completed write appends neither a capture nor an event
- local capture bodies use `scfd.captures.body_inline` while Files is unbound; the retention policy determines
  whether raw bytes may be retained, and `expires_at` records their expiry
- a `NULL` `raw_ttl` keeps a body with no expiry, and zero keeps none; every seeded policy that keeps bodies holds 60
  days, `meta` 30. A capture's expiry is set when it is written, so unchanged content is not captured again and its body
  goes at that time
- a host with the engine worker enabled scrubs expired bodies at start and then hourly: `body_inline` is cleared,
  `scrubbed_at` and `scrub_reason` (`expired`) are set, and the row, both hashes and `body_bytes` stay. No code reads a
  stored body: re-parses, previews and the read APIs work from readings and capture metadata
- a batch takes only captures that still hold a body, through `ix_captures_body_expiry`: a capture that kept none is
  neither read nor marked scrubbed, however many there are
- dedup accepts exact canonical URLs and declared origins, or substantial equal content/text with matching dates,
  prices and contacts; different declared origins and ambiguous candidates remain separate
- field precedence favours live links, then capture recency; `PostModel.FieldSources` names the
  supporting link for each resolved field
- a first direct 404 marks a link suspect; another independent check confirms gone; 410 confirms immediately;
  a refusal never supplies negative evidence and a source with no check capability abstains
- a check's `(link_id, run_id)` is unique so a replay cannot count as another check; captures older than a later
  absence observation cannot revive the post
- merge records the exact moved link identifiers in `scfd.post_merges`; undo restores them and records the pair
  in `scfd.post_keep_apart`, preserving both post identities
- the resolve writes a `scfd.post_revisions` row in its transaction when it creates a post (`updated_fields = {created}`)
  or raises its revision; `updated_fields` names the top-level `base` fields whose jsonb differs from the previous `base`,
  never `extraction`, `fieldSources` or `flags`, and is empty when only state or provenance moved. A merge records the
  loser's raised revision the same way; posts from before `006-source-groups` have no rows
- `updated_fields` comes from PostgreSQL's own jsonb comparison of the previous and the new `base`, so key order and
  spacing never count as a change; a revision already recorded stays as it is
- `ResolveAsync`: the stored `post-tags` answer overlays the resolved envelope on every resolve and, from a done
  `extract-event` answer about the same content, the event kind and an estimated start when the readers state none; a
  title or text with no done answer whose every source section implies tags gets them in code (`WriteImpliedTagsAsync`),
  any other queues tagging (`QueueTagsAsync`); one with done tags a subscriber wants queues extraction
  (`QueueFollowUpAsync`); the dedup number signature stays the readers' own; `increment` false means the write just
  created the post and records `created`; with `onlyIfChanged` an unchanged `base` writes nothing and returns false
- `NumberSignature` keeps the key names its hashed booleans had before they became predicates, so every stored `num_sig`
  still matches a new capture of the same post
- `WriteTagsAsync`: the answer is keyed by `(post_id, content_hash)`; the write-back keeps the title and text, so its
  content hash already has a done answer and queues nothing; the same resolve writes the event kind of a done
  `extract-event` answer about the same content, in one revision; identical tags leave `base` unchanged, with no
  revision and no event; a done answer clears the claimed queue row, any other outcome sets its retry time and error, and
  a direct call with no claim settles the waiting row for its hash; a done answer about the current content queues the
  extraction its demand wants
- `WriteImpliedTagsAsync` applies only when tagging is on and every link supplying the title and text sits in a section
  that declares tags (`ImpliedTagResolver`); it writes a done `scfd.post_tags` row with no model, which the resolve
  overlays as tier `Rules` tags in the same write, so the post raises no extra revision and no event and queues no
  tagging; a done answer for the content, a model's included, is never replaced, a failed or unavailable one is; the
  row's `prompt_hash` reads `rule:section-implied@1`; the row records the revision the write gives the post (`bump` more
  than its stored one); the result is the stored tags to overlay, or null when the post is not section-implied
- `ApplyImpliedTagsAsync` serves a worker that claimed its queued `post-tags` row (`post-tags backfill`, or a re-run no
  operator named a post or source for): the post resolves again, and a changed `base` raises its revision with
  `post.changed`, as any tag write does; it returns whether the current title and text now have tags a rule wrote
- `QueueTagsAsync` queues `post-tags` when tagging is on and every source supplying the title and text processes
  automatically; a waiting row takes the newer content and starts its attempts over
- `WriteExtractionAsync` stores the answer in one transaction; a done `extract-event` answer about the post's current
  title and text resolves the post again, so its kind and estimated dates become a new revision with `post.changed`; an
  answer that changes nothing (a listing, the same kind, a stated start) raises no revision; a failed or unavailable
  answer, and one about content the post has moved past, delivers nothing
- `QueueExtractionAsync` runs inside the write's transaction once the tags are done: the use case of the tagged subject
  type, when the demand gate wants a pair the tags match in the post's container (or in every container) and the content
  has no done answer for it; a host without AI or demand, or a container nothing is wanted in, skips it before any
  query; tags an operator asked for (`explicitRow`) queue extraction under a `manual` source too
- `QueueFollowUpAsync` reads what the new revision changed (`updated_fields`): a price that changed alone queues
  `extract-listing` over its done answer; a text set back to one with a done extraction queues `subject-resolve` for that
  answer, or `extract-listing` when the price moved after the answer and is not the one it states; nothing else about an
  extracted text queues work
- `QueueRerunExtractionAsync` carries the run: forced (a done answer is replaced) when the run asked for the tagged
  type's use case, or when the tags extraction reads changed and the demand wants the pair in the post's container,
  otherwise as after any tags; a run over listed or all sources asks only for what the demand wants, one over named
  posts for any post tagged with the use case's subject type
- a scrub batch skips a row another host holds, and a scrubbed row no longer matches, so hosts and repeats never overlap
- a new link's check capability is `full` when its source declares a check schedule on a pipeline, else `none`
- duplicate reference candidates (`ReadCandidatesAsync`) are the links with an equal projection hash or a similar text,
  best first; `ReadDuplicateCandidatesAsync` reads up to two posts a capture may be a copy of, unless kept apart
- `PostgresPostRepository` projects a post's base from the link its extras came from, else its first link;
  `ReadSourceAvailabilityAsync` returns null for a missing source and false when its mode or the catalog turned it off
- the processing-evidence read (`PostgresPostProcessingReadRepository`) runs in one read-only snapshot, so the post, its
  links and their results show as of the same moment; it takes no container lock and no row lock, so it neither waits
  for the container's writes nor holds them up
