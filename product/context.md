# SCFD product context

*Last updated: 2027-01-01*

## Current state

v0.4 is in progress; v0.2 closed on 2026-12-03. The engine is implemented: fetching, durable runs, generic readers,
deterministic extraction, posts and provenance, deletion checks, pull delivery and the reusable console, with the AI passes
(tagging, extraction, subjects, rental terms) on top. Module, HTTP clients and test fakes share conformance suites. The 17
named readers build into the same image through `Scfd.Api`: the event readers (Afisha, ANONS, CAEx, Craftfair/Hunarmand,
Uzexpocentre, Telegram) and the listing readers (OLX, BirBir, Domtut, Etagi, Hata, Immo, Joymee, Realt24, Realting,
SalomUy, Uybor), beside the Ocharo registry, setup and filter, and the Instagram and provider integrations
(the list: [package registry](../engineering/architecture/package-registry.md#source-readers)). Of these sources the host
registers only Afisha and OLX (developer, 2026-12-09), and no Instagram source. Fixture tests establish no live source
access; developer acceptance stays in the version track.

The dev SCFD runs this image. Ocharo pipelines capture on their profile cadence (cron windows for new pipelines; existing ones keep 6 hours
until reset), with a daily link check for individual-link sources. Events pulls their `wod.event.v1` subscriptions.
Tagging and extraction run on dev for every source that is on, where an operator turned on shared AI
(`Scfd:Processing:Ai:Enabled`), and subjects where `Scfd:Subjects:Enabled` is set. harvest-prod serves Haven's listing
searches (OLX, the one marketplace site the host registers; `engineering/deployment/deployment.md`). No proxy, CAPTCHA,
session or Instagram provider is configured; no account login or application has been made.

The shared host supports optional Identity BFF sign-in alongside service tokens and API keys. An explicit
organization/tenant binding and namespaced grants authorize browser access; organization owners have no global
operator authority. Browser writes require the session's CSRF token. The host persists tickets in PostgreSQL and
requires durable data-protection keys. The image serves the console at `/` beside `/api` (`deploy.yml` sites).

## Decisions

- 2026-10-27 — build configurable CAPTCHA, proxy/IP and account-session integrations as source-host extensions;
  credentials arrive later and providers start disabled.
- 2026-10-27 — keep direct HTTP as the default; expose leased transports and reusable Hosting composition. The source
  host composes Hosting rather than copying its controllers or authentication.
- 2026-10-27 — filter consumer delivery through host-registered predicates; preserve raw captures and lifecycle events.
  Only matching event candidates enter an Ocharo subscription; existing lifecycle updates stay deliverable.
- 2026-10-27 — challenges, blocks and rate limits are outcomes that pause the host lane, never deletion evidence.
  Source lists are windows; absence from a window is no deletion evidence. Uzexpocentre row checks stay off, since
  the shared calendar URL cannot prove a row still exists.
- 2026-10-27 — Afisha first, then three complementary sources, with no claim of a top-volume ranking. Keep local,
  regional and international opportunities; keep visitor, vendor, exhibitor, runway and artisan evidence apart.
- 2026-10-27 — setup starts no schedules by default, preserves existing operator choices and issues no tenant secret.
- 2026-10-27 — store normalized contact numbers as plain text and compare them directly for deduplication.
- 2026-10-27 — retain bounded capture bodies in PostgreSQL while Files integration is unbound.
- 2026-10-27 — compose the console from `fe-harvest/admin` (now `fe-scfd/admin`) in the shared platform chalk/forest style.
- 2026-10-27 — Events reuses Harvest pipelines and delivery; consumer prompts and schema selection remain its own.
- 2026-11-10 — sourcing is for internal use only, each item credited by its external link (events-integration #50). No person
  accepts sourced events; Events classifies them (#53), so subscriptions carry no `review` context.
- 2026-11-12 — merged `wod-sdk-beta.harvest-adapters` into this repository (events-integration #63): SCFD serves
  internal use only and authenticates every caller, so the source readers need no private repo. One solution, one
  image, one Wheelhouse product `harvest`; the source pin, the image build that downloaded public Harvest and the
  separate workflows are gone. A fixed outgoing route per source is allowed; rotating proxy pools stay out.
- 2026-11-17 — each pipeline gets its own console route rather than a panel, since pipelines will carry complex
  components of their own.
- 2026-11-17 — the posts list searches, filters and counts facets on the server over the whole source; the console
  never filters loaded posts itself.
- 2026-11-17 — Afisha collects its Russian sections only, for current events; the Ocharo registry carries no Uzbek
  Afisha channel.
- 2026-11-17 — BirBir keeps direct collection beside its import sections; it does not become import-only.
- 2026-12-05 — post revisions: the raw post keeps one content copy per changed capture, the source's original; the
  processed post keeps one row per raw revision, so the subject and dedup stages never re-parse, and a re-run with a
  newer prompt replaces that revision's row; the subject is the one merged version, rewritten in place with a revision
  number and field sources naming the post revision behind each field, never a copy.
- 2026-12-05 — capture bodies: the raw page HTML is kept 60 days after capture, so a fixed parser can re-read pages
  and recover fields such as image URLs; a parse that misses a field its source always has (images, price) counts as
  failed and writes no revision.
- 2026-12-05 — deletion: the link and the subject carry the deleted-externally state; the raw post gets no new revision
  when its link is deleted.
- 2026-12-05 — a processed post is one generic classification row plus one domain table (listing or event) for that
  domain's fields.
- 2026-12-05 — check schedule: one global config table replaces the per-source check policies. Every link is checked
  every 6 h until day 3, every 3 days until day 10, then weekly until day 60, since sale ads and early event
  announcements stay live for months; an event is also checked daily in its last 14 days. After the last step the link
  keeps its last known state and check date.
- 2026-12-05 — subjects: one base `subjects` table holds kind, name, state, revision and field sources; one typed detail
  table per kind (listing, event), keyed by the subject's id, replaces `facts jsonb`. Occurrences hang off the event
  table; post relations, keep-apart pairs and review flags stay on the base.
- 2026-12-05 — post table chain: `post_sources` → `post_links` → `post_captures` → `post_revisions`. A link is the post,
  one link per post, and the `posts` table goes. A revision points at its link directly, and its capture reference is
  optional so removing a capture never breaks it. `post_revisions` holds the parsed post with no AI. `processed_posts`
  is the generic processed row per revision.
- 2026-12-05 — paginated sources' previews capture only the post link; the follow-up capture reads the post's own page.
  `discoveries` folds into `post_links`. Feed sources (Telegram, Instagram) keep full previews.
- 2026-12-05 — merging happens only on subjects: `post_merges`, `post_keep_apart` and `post_duplicates` go.
- 2026-12-05 — subjects take one table per category level, each keyed by the subject id: `subject_listings` →
  `subject_real_estate` → `subject_apartments`. A category with no table of its own stops at the level above. A post
  whose category has no extractor gets status `unsupported` and no subject; a re-run picks it up once the extractor
  ships.
- 2026-12-05 — authors: `subject_authors` holds one row per platform account (source + external user id, name, phones,
  profile link). AI processing writes it and fixes casing and role. Each processed post points at its author, so one
  subject reaches every author who posted it.
- 2026-12-05 — one global SCFD config table comes first; the check schedule, retention, host policies and subject
  algorithms move into it in later v0.4 iterations, and link checks run under it.
- 2026-12-05 — `usage` becomes `resource_usage`, with `meter` renamed to `resource`.
- 2026-12-05 — embeddings are off until search and RAG work: `post_embeddings` goes and its code is turned off.
  `post_texts` stays as it is until then.
- 2026-12-05 — source categories are kept in sync with each registry by a runtime sync.
- 2026-12-08 — until 2026-12-31 any change may drop the production database and reset its data; SCFD has no
  external users, so no change needs a migration that preserves data (developer).
- 2026-12-09 — the host registers only Afisha's and OLX's websites; the other readers stay in the code, unregistered
  (developer).
- 2026-12-11 — package publishing is paused; the publish workflow runs only by hand until extraction (developer).
- 2026-12-14 — SCFD holds no permission for a source (developer).
- 2026-12-31 — the reset rule of 2026-12-08 is extended with no end date set: any change may still drop the production
  database and reset its data (developer).
- 2027-01-01 — the console and the API speak English only, and no translation stays in the code (developer). The
  components built for English, Russian and Uzbek stay in git: [`65f2608f`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/65f2608f90525d74101b0269af810bf9a208386c)
  is the last commit that holds them. Start there when a second language is needed:
  - the console's language switch and text modules: `i18n` in `fe-scfd/src/to-extract/foundation/` and
    `texts` in `fe-scfd/src/admin/scfdConsole/`
  - the API's translated errors: `ErrorTranslation` and `Localization` in the staged SDK core's `Web/`
  - texts stored beside rows: the tables `content_publisher_texts` and `taxonomy_node_labels` (migrations 002 and 015)
- 2027-01-01 — no source or pipeline has an AI mode: without AI nothing gets processed, so AI runs wherever the source or
  the pipeline is on, and an operator turns those off instead (developer).
- 2027-01-01 — AI cost is no concern yet: a $200 monthly credit went unused two months in a row. The spend cap
  (`Scfd:Processing:Budget:LimitUsd`) may stay empty, and cost alone is no reason for another switch (developer).

## Acceptance

The version track retains the developer's manual checkboxes. ANONS list access returned 403 on one direct request;
its reader is fixture-verified and unattended list access stays unconfirmed. Rendering and webhooks remain separate work;
exact boundaries live with each implementation lane.
