# Sources

`ContentSourceEntity` maps to `scfd.content_sources`. `IContentSourceRepository` and
`PostgresContentSourceRepository` read and write that identity, which pipelines and categories reference.
In the [package sync](../ContentPackages/content-packages.md), `ContentSourceSyncService.SyncAsync` proposes each
declared source under the stored id of its accepted publisher and upserts the range once. It fails the sync at the
`Sources` stage, before writing a source, when a publisher is not accepted. It returns every accepted source as a copy
with its stored id, the ids it inserted and the counts. A source that no declaration names is never written. A changed
publisher, platform or URL fails the range and the whole sync.

A row says what is stored. [`EligibleContentSources`](Services/EligibleContentSources.cs) says what this host may run:
the ids its last committed sync accepted, held in memory. A source whose package is not loaded keeps its row, settings,
posts and history, and stays readable.

`ContentSourceSettingsEntity` maps to `scfd.content_source_settings`. The row has its own ID and a unique
`ContentSourceId`. A source can have no settings. Loading settings also loads `ContentSource`, while reading a
source alone leaves `Settings` unloaded. `PostgresContentSourceSettingsRepository` creates rows and updates the model
processing mode; it has no write of a whole stored row, which would undo a concurrent catalog stamp.
`ListContentSourceIdsWithoutSettingsAsync` answers, in one query, which of the given sources have no row;
the sync hook fails the sync for a stored source without one.
Settings equality compares stored values. Hashing uses the row and source IDs. Formatting shows the settings ID.
None of these operations follows the navigation back to the source.
See the [declaration and storage contract](../../../../../development/source-catalog.md#post-source-declaration-and-storage).

The read side of the console's Sources area. `IContentSourceOverviewBroker` answers one overview per registered source
the instance keeps on, the posts one source shows, the posts the AI passes processed and a post's revisions;
`AddScfdContentSources()` registers the PostgreSQL implementation. Content publishers and display names are the
registry's (`Registration/`), the reading pace the engine's (`IRunBroker.SetReadingPaceAsync`).

| Implements (Abstractions) | Over |
|---|---|
| `Sources.IContentSourceOverviewBroker` → `ContentSourceOverviewModel` (sections, last Post FollowUp Capture, 14-day series, health), `ContentSourcePostModel`, `ContentSourceProcessedPostModel`, `Posts.PostRevisionModel` | sources and pipelines through `IRegistrationBroker`; reads `scfd.runs`, `scfd.post_links`, `scfd.post_link_pipelines`, `scfd.captures`, `scfd.posts`, `scfd.post_revisions`, `scfd.subscriptions`, `scfd.host_state`, `scfd.host_lane`, `scfd.post_tags`, `scfd.post_extractions`, `scfd.taxonomy_nodes`; the AI module's `IInferencesBroker` when the host composes it |

- The overview reads the lanes' tables for all registered sources.
- A source this host has not loaded (`isAvailable: false`) passes through `ContentSourceAvailabilityRules` after the
  rules below: it is `idle`, with no next run, no collecting section and no manual kind. Its summary keeps each
  stage the settings and adapter allow, though the stage list reports it unavailable, with no `nextDueAt` and never
  `isOverdue`.
- `status`: a source whose own status is not `active` is `idle` when `paused` and `needsAttention` otherwise. An `active`
  one is `needsAttention` while the host is paused, even with a run queued behind the pause; else `collecting` while a run
  of the source is queued, running or paused; else `needsAttention` when the host has failed 3 or more times in a row
  (host or lane), the last collection or processing run failed, or a section stage needs attention
  (`ContentSourceSummaryRules.IsAttentionNeeded`: its newest finished run failed — the summary's `stageFailed` item; a
  late schedule does not count); else `healthy` when a section collects; else `idle` (`ContentSourceOverviewRules`). The
  stages come from the summary's own builder (`SectionStages`) over one `StageRunsAsync` read of every listed readable
  source's pipelines, so the overview stays a fixed number of queries.
- A section collects when its source is readable, its pipeline is `active` and a capture, preview, follow-up capture or
  content processing schedule is enabled, not manual and not disabled. `captureEvery` and `checkEvery` are the enabled
  capture and check rows' intervals; `nextDueAt` is the earliest due time of those collection schedules while the section
  collects.
- `lastPostFollowUpCapture` is the newest capture or follow-up capture run across the source's pipelines; a section's
  `lastRun` is its newest run of any kind; `at` is `finished_at`, else `queued_at`; `reasonType` reads the stored
  snake_case `completion_reason_type`.
- `newPostsDaily` counts the source's links by `first_seen_at` over 14 UTC days, oldest first, today last.
- Summary (`ModuleContentSourceOverviewBroker.Summary.cs`): one source's Overview tab, built by `ContentSourceSummaryRules`
  (Abstractions) over the stage availability of `Engine/PipelineStages` and the Post FollowUp Capture backlog of
  `Engine/PostgresDiscoveryRepository`. It reads in
  four queries whatever the section count: each stage's last finished and active run, each section's pending and
  subscribers, the 7-day runs needing attention (`RunSqlConstants.NeedsAttention`) with the last successful details run,
  and the 371 UTC days of finished stage runs and first-seen links. The overview's two health reads follow;
  an index on the finish time serves the finished-time ranges. Rules: `../../../../../architecture/contract.md` §
  Sources overview.
- A section's `posts` counts the posts its pipeline found first: of the source's links of a post, the earliest `first_seen_at` in
  `scfd.post_link_pipelines` (`../Delivery/delivery.md` § Which pipeline found a post). The captures are not read. Merged posts are
  left out, and a post counts once per source. Pipelines that found a post at the same moment are none of them first, so an
  import into a source with several pipelines counts under no section; with one pipeline it counts under that one.
- The Posts and Processed lists still name a post's section by the run of its earliest capture from the source, so a post imported
  into a source with one pipeline counts under the section and is listed without one.
- `imageUrl` is the first `image` in the post's `base.media`, omitted when there is none: the asset route of its
  source-asset copy (`scfd.source_assets`) when a file is stored, else the source `url`. No step writes `fileRef` onto
  the post; the `wod.event.v1` pull fills it on the wire from the same copy (`../Delivery/delivery.md`).
- Health: the planner resolves the host from adapter `SourceUrl`/`HostKey`, falling back to the source URL's host;
  publisher identities on one provider share that host. The pace is `scfd.host_state.min_delay_ms`
  (2000 ms with no row); a pause shows only while it lasts, the latest of the host's pause, its Retry-After and its
  lanes'; `lastRefusal` is the newest run whose fetch outcome is a refusal or a challenge.
- The pace is per host, so setting it for one source paces every source on that host.
- Processed (`ModuleContentSourceOverviewBroker.Processed.cs`): the source's surviving posts that have a done
  `scfd.post_tags` row — the one about the current title-and-text hash (`PostTagsContent.SqlHash`), else the newest —
  with its domains labelled from `scfd.taxonomy_nodes` and `scfd.taxonomy_node_labels`, one subquery each per shown domain, and the `extract-event` or `extract-listing` row of the tagged
  type about the same hash; no relevance verdict is read or shown. Filters and the `(first_seen_at, id)` cursor follow
  `ContentSourceProcessedQueryRules`. The route `{provider}/{model}` splits into provider and model; cost and latency come
  from one `IInferencesBroker.ListAsync` per post revision the page's answers name (subject `scfd:post:{id}@{revision}`),
  matched by `inference_id`; without the AI module both stay empty.
- Processed post (`ModuleContentSourceOverviewBroker.Processed.cs`, `.ProcessedEvidence.cs`): the same read of one post
  id, so a post another source holds or one with no done tags row is not found. `EvidenceOf` reads the quotes from the
  stored extraction answer: `fieldEvidence`, `occurrences[i]`, `prices[i]`, `registration.opens`/`.deadline` and
  `languages` (event); `price`, `space.level` and `rentalTerms.{deposit,minimumStay,advanceRent,utilities,commission}`
  (listing). A quote that is empty (a repaired or dropped one) is left out. Each pass's `inferenceId` is the row's stored
  `inference_id`.
- The overview is one query per table for every source together, so it costs the same few round trips however many sources
  it holds; it reads the run, post and delivery tables whether or not the host registers their brokers.
- Its two counts read every link: `PostCountsSql` a source's posts, `SectionPostsSql` the posts each section found first. They run at
  once on two connections, each over an index in the order it counts by, so neither sorts the links nor
  opens a post that was not merged. A post with several links in one source is the rare case and is counted apart.
  A post saved while they run may count in one and not in the other until the next read.
- The overview's state and the summary's sections share `SectionStages`, so a failed stage means the same in both;
  `StageRunsAsync` is one indexed lookup per pipeline, stage and state, in one query, also for a stage that never ran, and
  `ReadRefusalsAsync` one per pipeline over the runs that kept an outcome; `SectionCountsAsync` counts a
  section's backlog (pending and failed) by the stage list's own count.
- `LastPostFollowUpCapturesAsync` takes each source's newest run of the kinds across its pipelines, with `successful`
  the newest completed or partial one (`ContentSourceCollectionSelection.IsSuccessful`); `SummaryRunsAsync` reads the runs
  needing attention in the window by `RunAttention.IsMatch`, as the store repeats it, and the last successful details
  run, the overview's `lastSuccessfulPostFollowUpCapture`; `RunReadProjection.Captured` prefers the new-post count to
  the capture count.
- `ContentSourceOverviewRules.SeriesStart` is midnight UTC `OverviewDays` − 1 days before today; `DailySeries` drops days
  outside the window and counts a missing day zero; a host's pause that has ended reads as none, its stored pause reason
  reads in snake_case or in the member name an older writer left, and a lane backs off only for a challenge it recorded.
- Post list reads: a filtered page reads over one repeatable-read snapshot. `PostsScanSql` feeds the selection what it
  filters, sorts and counts by, for every post of the source or the exact one; the selection settles the page, and
  `PostsSql` reads the page's posts in full, with their images, listings and event dates. The newest-first list needs no
  selection: it reads its page's ids (`NewestPostIdsAsync`), then `PostsSql`. Both statements take a post's first link of
  the source by `first_seen_at`, then id.
- Both scans come from `ScanSql` and read columns alone: `posts.title`, `posted_at_text` and `primary_locale` are
  generated from `base`, since opening a stored document reads some three pages a post. Only a search opens one, for a
  post whose title does not hold the text. The scan starts from the source's links and grows with the source.
- The selection stays in C#, over the scan's rows. An adapter names a post's section from its address
  (`IContentSourceConfigurationProvider.ReadPostFilter`) and a posted date reads in the adapter's time zone, which SQL
  could only repeat. A row stays a few facts (`ContentSourceQueryFacts`), its address among them only where the adapter
  declares a facet of its own: only the page's posts become models.
- A post's language is the one its text was read as; the locale of its page counts only for a text that tells none
  (`../Extraction/extraction.md` § Language).
- A list scan's estimate passes the JIT thresholds, so `WithoutJitAsync` turns JIT off for the transaction.
- Each post's pipeline is that of its first capture, read by one join over the captures, not one search per post.
- Processed page reads in two phases over one snapshot: `ProcessedScanSql` gives the general filter set every processed
  post's filter, sort and facet fields, each with the subject type of the tags answer it picks (the done answer about
  the current title and text, else the newest done one). The done answers of the source's posts are read in one pass and
  grouped per post, not looked up post by post; the content hash is worked out only for a post with more than one.
  Then `ProcessedSql` reads the page's posts in full, in the page's order, with the extraction of the tagged type about
  that answer's content, newest first seen first. `PostCountsAsync` counts the source's non-merged posts with a
  completed `scfd.post_tags` row, the rule the unfiltered total uses.
- `ProcessedAnswerText.StoredKind` reads text naming no kind, comma-separated names included, as other; a listing
  price's currency shows in capitals, none for an unsure one (an answer of the first version wrote the code itself).
