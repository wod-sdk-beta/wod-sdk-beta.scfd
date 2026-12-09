# Posts/

The post store resolves one post from the links that show it. `IPostBroker` exposes capture writes, observations,
container-scoped reads, merge and unmerge; `AddScfdPosts()` registers the PostgreSQL implementation.

| Implements | Over |
|---|---|
| link upsert by `(post_source_id, external_key)`, dedup tiers 0–2, `ResolvePost`, merge and undo (`move_link`), the link state machine and the post rollup | `Readers.Capture`, `Extraction.PostEnvelope`, `Steps.LinkObservation`; states `Posts.LinkStatus`, `Posts.PostStatus`, roles `Posts.LinkRoleType` |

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
- field precedence favours live links, then source authority and capture recency; `PostModel.FieldSources` names the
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
