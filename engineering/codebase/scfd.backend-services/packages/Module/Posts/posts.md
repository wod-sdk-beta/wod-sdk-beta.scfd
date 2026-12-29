# Posts/

The post store resolves one post from the links that show it. `IPostBroker` exposes capture writes, observations,
reads, merge and unmerge; `AddScfdPosts()` registers the PostgreSQL implementation.

| Implements | Over |
|---|---|
| link upsert by `(content_source_id, external_key)`, dedup tiers 0–2, `ResolveAsync`, merge and undo, the link state machine and the post rollup | `Readers.Capture`, `Extraction.PostEnvelope`, `Readers.LinkObservation`; states `Posts.LinkStatus`, `Posts.PostStatus`, roles `Readers.LinkRoleType` |

- Owns: `scfd.posts`, `scfd.post_texts`, `scfd.post_links`,
  `scfd.link_schedule`, `scfd.link_readings`, `scfd.link_events`, `scfd.link_check_log`, `scfd.captures`
  writes (monthly partitions; `CapturePartitions` keeps three months ahead), `scfd.post_revisions`
  writes.
- `posts.title`, `posted_at_text` and `primary_locale` are generated from `base`, for the reads that look at every post:
  the document stands outside its row, so a read of one member opens all of it.
- Rules: a capture row only on a content-hash change; the post is derived from readings and the stored `post-tags` and
  `extract-event` answers (`Tagging/`, `PostExtraction/`), and only an unchanged capture patches it in place, refreshing
  `base.media`; no run infers `suspect` from a link missing in its enumeration; unverifiable links abstain.
- Emits, in the same transaction: `post.new`, `post.changed`, `link.state` rows through the Delivery lane's log; a
  resolve queues `post-tags` for a title and text with no done answer (`scfd.post_work`), and a done tags answer
  queues the `extract-event` or `extract-listing` its demand wants (`PostExtraction/`).
- a post whose title and text come only from sections that imply tags gets them in its first write (`ImpliedTagResolver`,
  `Tagging/tagging.md`) and queues `extract-listing` directly when the demand wants it; a done `extract-listing` answer
  about the current content raises `post.extracted` on the subscriptions that hold the post (`WriteExtractionAsync`), with
  no revision of its own
- capture writes and subscription backfills share the posts lock, an advisory transaction lock; a content projection's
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
- the same worker creates the missing monthly partitions of `scfd.captures` at start and then daily, as a migrating
  startup does. A month whose captures already sit in `scfd.captures_default` keeps them there and gets no partition; the
  host logs that once as a warning
- dedup accepts exact canonical URLs and declared origins, or substantial equal content/text with matching dates,
  prices and contacts; different declared origins and ambiguous candidates remain separate
- field precedence favours live links, then capture recency; `PostModel.FieldSources` names the
  supporting link for each resolved field
- a first direct 404 marks a link suspect; another independent check confirms gone; 410 confirms immediately;
  a refusal never supplies negative evidence and a source with no check capability abstains
- the links with a check capability decide a post's status while it has any. Once they are all gone the post stays gone,
  also when a source without checks lists it: that sighting proves only its own link. It is live again when a link with
  checks is seen or captured, and until then it reaches no new subscriber (`Delivery/delivery.md`)
- a link ends on its newest read, whatever order workers store their results in. Reads are compared by the time their
  page was read (`Capture.CapturedAtUtc`, `LinkObservation.ObservedAtUtc`), in the microseconds PostgreSQL keeps, never
  by the time they were stored
  - text: a capture older than the newest saved read, whether that one had changed or not, is ignored. That read is the
    later of `link_schedule.last_read_at` and `post_links.latest_captured_at`, since a host of an earlier version sets only the
    second. A check that only saw the page is no read of its text and does not move that time
  - state: the newest evidence is the later of `last_seen_at` and `last_checked_at`. An observation that is not newer is
    written to `scfd.link_check_log` and does not change the link; `last_checked_at` moves only with evidence the link
    took, and the read model shows the log row of that time
  - a capture read before the page was found missing cannot revive the link; when its text is the newest one, the post
    takes the text and keeps its state
  - evidence of equal time moves no state again: a restoring capture and the sighting of the same read give one state
    and one revision, and the sighting still counts as a check
  - an observation without a time is taken as read when it is stored, and always applies
  - an observation, and a capture over HTTP, dated more than 5 minutes ahead of the storing host's clock is refused
    (`PostEvidenceRules`); a capture this host's own reader made carries the same clock and is not checked
  - two hosts whose clocks differ by seconds can order two reads within those seconds the wrong way; the next check,
    eligible six hours after the newest evidence, settles the link
- a suspect link seen again is `live`; only a gone one is `relisted` and counts in `relist_count`. A relisted link stays
  so until an observation newer than its newest capture sees it again
- a check's `(link_id, run_id)` is unique so a replay cannot count as another check
- merge records the exact moved link identifiers in `scfd.post_merges`; undo restores them and records the pair
  in `scfd.post_keep_apart`, preserving both post identities
- the resolve writes a `scfd.post_revisions` row in its transaction when it creates a post (`updated_fields = {created}`)
  or raises its revision; `updated_fields` names the top-level `base` fields whose jsonb differs from the previous `base`,
  never `extraction`, `fieldSources` or `flags`, and is empty when only state or provenance moved. A merge records the
  loser's raised revision the same way
- a revision row holds the hash of its title and text (`content_hash`, the key of a stored answer) and of its prices
  (`prices_hash`), so the cap on invalid answers finds every revision of a text that comes back
- `updated_fields` comes from PostgreSQL's own jsonb comparison of the previous and the new `base`, so key order and
  spacing never count as a change; a revision already recorded stays as it is
- `ResolveAsync`: the stored `post-tags` answer overlays the resolved envelope on every resolve and, from a done
  `extract-event` answer about the same content, the event kind and an estimated start when the readers state none; a
  title or text with no done answer whose every source section implies tags gets them in code (`WriteImpliedTagsAsync`),
  any other queues tagging (`QueueTagsAsync`); one with done tags the operators' list names queues extraction
  (`QueueFollowUpAsync`); the dedup number signature stays the readers' own; `increment` false means the write just
  created the post and records `created`; it returns the post's status before the write; with `onlyIfChanged` an
  unchanged `base` writes nothing and returns null
- `PostDuplicateRules` (`packages/Abstractions/Posts`), shared with the fake, says which readings are never one post by
  their text alone: other contacts, another number signature (dates and prices), or a link that is a reply or a part of a
  post. The intake's candidate query compares the contacts in SQL (`link_readings.contacts`), to the same effect
- The duplicate check compares two media addresses by their path alone on a host whose addresses a source's package names
  as signed per request (`SignedMediaHosts`); a host composed without that package compares the whole address
- `NumberSignature` hashes the names its members had before v0.4.1 (`role`, `precision`, `certainty`, `yearInferred`, `negotiable`), so
  every `num_sig` an older store holds still matches a new capture of the same post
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
  type, when the demand gate wants a pair the tags match and the content
  has no done answer for it; a host that neither extracts nor resolves subjects skips it before any
  query; tags an operator asked for (`explicitRow`) queue extraction under a `manual` source too
- `QueueFollowUpAsync` reads what the new revision changed (`updated_fields`): a price that changed alone queues
  `extract-listing` over its done answer; a text set back to one with a done extraction queues `subject-resolve` for that
  answer, or `extract-listing` when the price moved after the answer and is not the one it states; nothing else about an
  extracted text queues work
- `QueueRerunExtractionAsync` carries the run: forced (a done answer is replaced) when the run asked for the tagged
  type's use case, or when the tags extraction reads changed and the demand wants the pair,
  otherwise as after any tags; a run over listed or all sources asks only for what the demand wants, one over named
  posts for any post tagged with the use case's subject type
- a scrub batch skips a row another host holds, and a scrubbed row no longer matches, so hosts and repeats never overlap
- a link's check capability is `full` when a pipeline of its source declares a check schedule and a check run can read
  the source: its adapter has a `check` plan and it is no import source (`StoredLinkChecks.CanCheck`); else `none`. A
  host without the source's adapter, such as a public one, trusts the schedule. A new link takes the capability as it is
  saved; a check schedule added or turned on later (a pipeline declaration, an update, a schedule change or turn-on, the
  plan's sync) gives it to the source's stored links in the same transaction, under the posts lock
- duplicate reference candidates (`ReadCandidatesAsync`) are the links with an equal projection hash or a similar text,
  best first; `ReadDuplicateCandidatesAsync` reads up to two posts a capture may be a copy of, unless kept apart;
  each rule (URL, declared origin, content, text) is a `UNION ALL` branch with its own index, since one `OR` reads the store
- the text search compares only the texts of links whose reading has the same `link_readings.match_key`
  (`ix_link_readings_match_key`). The store computes the key from the reading: the date values, the price amounts, the
  contact values, the media types and the digits of the title and text, all of which `ContentSimilarity` wants equal
  - the key is per link, not per post: a post of two links with different prices is found by the price of either
  - it may be coarser than the rule, never finer: a copy with another key is never offered. A rule relaxed in
    `ContentSimilarity` is relaxed in the column too; `PostDuplicateLookupTests` compares the two over pairs of readings
  - no index serves the comparison itself, so its cost is the size of the group: ads with no digit in their text, one
    price and equally many images are all compared with each other
- when a reference changes, each of its copies is matched by projection hash and against the references already found in
  that save, and only then by text. One save runs at most 16 text searches (`TextSearchLimit`); a copy past them stands
  alone until its own reading changes
- `scfd.post_texts` holds a text per language the post still has: a resolve deletes a text whose link left the post or
  now reads in another language, so no new post matches a text the post no longer shows
- `PostgresPostRepository` projects a post's base from the link its extras came from, else its first link;
  `ReadSourceAvailabilityAsync` returns null for a missing source and false when the catalog turned it off
- the processing-evidence read (`PostgresPostProcessingReadRepository`) runs in one read-only snapshot, so the post, its
  links and their results show as of the same moment; it takes no posts lock and no row lock, so it neither waits
  for the post writes nor holds them up
