# SCFD — Backlog

*Last updated: 2026-12-24*

Every unbuilt item, grouped; top of each group = next. Shipped work lives in [`version-track/`](version-track/).
Shape: wod-ws/conventions/planning/version-track/version-track.md

## v0.5

### Iteration 3 — Marketplace setup

- [ ] Ability to compare live BirBir and OLX captures on Haven's feed
  - [ ] Keep the current apartment rental category
- [ ] Ability to measure AI rental terms on labeled listings
  - [ ] Compare accuracy, cost and latency against rules only
- [ ] Ability to read BirBir fields with refined enums and bounds

### Iteration 10 — AI tagging

- [ ] Ability to measure `post-tags` on a labeled dev sample

### Iteration 11 — AI extraction

- [ ] Ability to measure both extraction prompts on a labeled dev sample

### Iteration 12 — Subjects

- [ ] Ability to review `subjects report` and its flags on dev

### Iteration 14 — AI evals

- Native structured output for the extraction schemas is listed in [Engine](#engine)

### Iteration 16 — Evidence checks

- [ ] Ability to read utilities inclusion words and partial cues
- [ ] Ability to audit follow-up captures: count, time and spend per source and check policy, as the denominator for
  what checks cost (developer, 2026-12-08)

### Iteration 26 — Generic routes

- [ ] Ability to drop each channel's fashion filter subscription after SL9

### Iteration 27 — Sonnet tagging

- [ ] Ability to report `post-tags` cost per model
- [ ] Fix `--since` to read a date within the current day
  - `--since 2026-11-21` exited 1 with no output

### Iteration 28 — Listing extraction v2

- [ ] Ability to run the new listing prompt on harvest-dev
  - register a prompt version with `extract prompt` and read a model answer back

### Iteration 29 — Listing route

- [ ] Ability to run the listing route on harvest-dev
  - apply `Wanted__1__*` and `marketplace setup --model-processing auto`; read one OLX ad's `post.extracted` back

### Iteration 30 — Spend guard

- [ ] Ability to read the spend guard on harvest-dev
  - run `processing budget` with `LimitUsd` set

### Iteration 33 — Pipeline verbs

- [ ] Ability to run Haven's OLX searches on harvest-prod at a 15 s pace
  - `pipelines pace --source site/www.olx.uz --tenant haven --ms 15000` through Wheelhouse Run

### Iteration 34 — Haven listing evals

- [ ] Ability to reach 0.90 on author kind
  - v7 holds 0.600 strict, 0.713 rule 12 and 0.850 coarse; the next prompt round reads harvest-prod's volume answers

### Iteration 38 — Seller-published phones

- [ ] Ability to read the share of OLX posts with a seller phone
  - on a release at or after `b42f8de`, once OLX's outgoing route (D1) is decided
  - 29 of 180 stored OLX posts carried one on 2026-11-21, 27 of them in the seller's display name

### Iteration 40 — Catalog walks from the host verb

- [ ] Ability to walk Joymee's whole catalog on harvest-prod
  - capture off, discover every 1h, harvest every 30m, through Wheelhouse Run

### Iteration 41 — Joymee attributes and account type

- [ ] Ability to score v10 against v7 on OLX volume
  - once OLX collects from harvest-prod again

### Iteration 42 — Ocharo Wave 5: unranked publishers

- [ ] Ability to provision Wave 5 on harvest-dev
  - run `ocharo setup --model-processing auto --schedules --selector --selector-reset`
  - then `ocharo status` and `post-tags report`
- [ ] Ability to read a dated, AI-classified post per Wave 5 source
  - at least 1 from each of the 21 sources in a bounded run

### Iteration 43 — Auto-off after failed runs in a row

- [ ] Ability to read each harvest-prod pipeline's `autoOff`
  - `pipelines show` through Wheelhouse Run after the release

### Iteration 44 — Stage tuning per pipeline

- [ ] Ability to run Haven's OLX sections on harvest-prod, tuned
  - discover every 5m with `--walk full` or `--walk new`, the developer's pick
  - harvest every 15s with `--batch 50 --gap-ms 250 --parallel 4`, through Wheelhouse Run

### Iteration 45 — No-loss byte savings on proxied fetches

- [ ] Ability to see wire vs decoded bytes per OLX run on harvest-prod
  - once the IP server is configured

### Iteration 47 — Phone console

- [ ] Ability to read every console page and view well on phone and tablet
- [ ] Ability to read a redesigned source card
- [ ] Ability to read post and processed cards tuned to an event's type
- [ ] Ability to read post and processed cards tuned to a listing's type

### Iteration 48 — Source page pass

- [ ] Rebuild both lanes on a re-packed local fe
  - check both bugs and the source page at 320, 375, 425, 767, 768, 1023, 1024, 1440
- [ ] Apply the new names to the live lanes
  - source `PUT`; setup keeps existing source names
- [ ] SDK vector pass over three components
  - [ ] Scroll `TabsGroupList` with edge cues
  - [ ] Fix the `Tooltip` enter flash
  - [ ] Fix the `SourcesGallery` snap-back on a late URL echo
- [ ] Discuss the long source names
  - the unprovisioned Ocharo registry publishers, for example "Hunarmand and Craftfair", 24 characters
- [ ] Source page pass, rest of the page top to bottom
  - Overview cards, Posts, Processed, Pipelines, Activity, Settings at all checkpoint widths, then the Sources list

### Iteration 49 — Overview refinement

- [ ] Ability to read Attention and Categories side by side
  - Attention left, Categories right; stacked on phone
- [ ] Ability to pick a category from label tiles that apply on tap
  - at most 2 columns; built locally, extracted to the SDK once approved
- [ ] Ability to read an activity-grid day card, one line per figure
- [ ] Ability to open a grid day in the Runs tab from its card on touch
  - built locally first, extracted to the SDK later
- [ ] Fix the sticky filter bar spacing on Posts and Processed
  - 12 px above and below, held while pinned
  - no band under the tabs when nothing sticky follows
- [ ] Ability to tap the whole row on phone
- [ ] Fix the header's "4 days" and "due" labels
- [ ] Ability to start the activity grid at the first activity
- [ ] Ability to open posts with issues in Processed from an Overview stat
  - needs a backend count and a capture-flag filter
- [ ] Move the refresh button into the `FilterSummary` actions slot

### Iteration 50 — Terminology

- [ ] Ability to read the glossary's terms across UI, contracts and docs
- [ ] Ability to list queued and running runs across sources on a new page
  - an Activity page in the menu bar

### Iteration 51 — Pipeline merge

[Pipeline targets](version-track/v0.4/pipeline-targets.md) lists what a merge breaks today and what to prove first.

- [ ] Ability to walk each enabled category in one Post Preview Capture
- [ ] Ability to read a failed category in Post Preview Capture history
- [ ] Ability to scale a Post Preview Capture's request limit per category
- [ ] Ability to run Post FollowUp Capture and Post Content Processing
  - as one pipeline per source
- [ ] Add `captures.pipeline_id` before the merge
- [ ] Decide the category record (D2)
- [ ] Ability to read an Attention row naming the pipeline or one category
  - e.g. "Post Preview Capture failed · Apartments"

### Iteration 52 — Close-out

- [ ] Check every console page at 320, 375, 425, 767, 768, 1023, 1024, 1440
- [ ] Deploy to Wheelhouse dev, then prod
- [ ] Move on to the other tabs and filters

### Iteration 53 — Blocker resolvers

- [ ] Ability to record each blocker at its level in one blocker table
  - [ ] Merge `host_state`, `host_lane` and `host_policies` into one host row
  - [ ] Move `robots_policy` off sources: pipeline runs record blockers (`permission` and `posture` go in v0.4)
- [ ] Ability to resolve a blocker through its kind's resolvers, opt-in per source
  - [ ] Wire the CAPTCHA solver, the browser renderer, egress switching and account sessions
- [ ] Add a real browser renderer behind `IBrowserRenderer`
- [ ] Ability to start each fetch with what worked last time for it, such as a plain fetch or a render, kept
  in a cache so a fetch reads no row (developer, 2026-12-08)
- [ ] Ability to prove each resolver against a fake origin that raises its blocker
- [ ] Ability to pause only the blocked level and read why in the console

### Iteration 54 — Parser drift detection

- [ ] Ability to detect a source's changed page classes before they corrupt posts
  - [ ] Sample several posts per source and compare which fields each parse fills
  - [ ] Flag a source whose parses still succeed but stop filling a field they used to fill

### Iteration 55 — Cross-publisher dedup

- [ ] Settle dedup across publishers after v0.4: whether their posts merge, and which copy leads (developer,
  2026-12-08)
  - Until then the current global dedup stays as it is. The iteration starts with dedup within one publisher,
    then moves to global.
  - A fixed per-source authority misleads: a store's own Instagram can advertise another brand.
  - Weigh the compute a per-post ranking costs.

### Iteration 56 — Product stages

- [ ] Define SCFD's product stages and the one where compatibility starts (developer, 2026-12-08)
  - Until SCFD is confirmed reliable, breaking changes, data included, need no compatibility path.

### Verification

- [ ] Run Haven's `marketplace status` on dev → each search holds events.
  - failed 2026-11-18: OLX blocks dev fetches for houses and daily-rent
  - needs the developer's call: an outgoing server, or move to the next Feature version
- [ ] Run a BirBir collection locally → listings carry the declared fields.
  - blocked 2026-11-18: BirBir answers the identified reader with a JavaScript challenge, so the host pauses
  - the reader's fixture tests pass; needs the developer's call
- [ ] Process an OLX capture on `rental-terms@2` → quoted evidence shows.
- [ ] Capture Teplo Fest locally → posts saved, images served from Files.
- [ ] Read a tagged post on dev → it carries no relevance verdict.
  - reworded 2026-12-03: `b6a68dc` removed the verdict and `037-drop-post-verdict` strips stored ones
- [ ] Run Afisha's capture on dev for a day → runs admit new posts.
  - while the listing holds any new post
  - dev 2026-11-21: 20 runs over two sections read 0 new except 3 and 6 on 11-20
  - no read shows whether the listing held unseen details, so it stays open
- [ ] Run ANONS 6 pages, 30 s pace, a day on dev → no 403s, on schedule.
  - dev 2026-11-21: no 403, but all 11 runs since 11-18 meet a challenge page and end `partial/source_outcome`
  - held, never bypassed
- [ ] Open a source paused behind a queued run → it reads Needs attention.
  - dev 2026-11-21: paused craftfair.uz and hunarmandlar.uz read Needs attention
  - none was paused behind a queued run, so that case stays open
- [ ] Filter dev Processed posts → a `{n} of {total}` pill leads the row.
- [ ] Pull a selector page locally → events carry `match` and `context`.
- [ ] Drop a held post by selector → one `post.unmatched` with `resync`.
  - on the old cursor
- [ ] Tag a pending post locally → its first selector event is `post.new`.
- [ ] Explain CAEx Build & Co and a marathon on dev → `noMatch`.
  - dev 2026-11-20: CAEx Build & Co `noMatch` on `no-subject`
  - no marathon post exists in Ocharo's container (157 posts); that half rests on SL7's golden case
- [ ] Judge a beauty expo with and without clothing → `match`, `noMatch`.
  - the exclusion is `except:style-fashion/beauty`
  - dev 2026-11-20: Beautyworld Tashkent 2026 `noMatch` on it; no dev beauty post carries a clothing topic
  - the `match` half rests on SL7's golden case
- [ ] Run `subscriptions diff` on dev daily → each line is recorded.
  - in `selector-shadow.md`
- [ ] Change a selector, extraction on → `extract-event` queues new pairs.
- [ ] Run Events' `intake check` after cutover → `ocharo-events` is `ok`.
- [ ] Open Ocharo dev after cutover → Visa Fashion Week, TFT Expo list.
  - Texworld (past), CAEx Build & Co and marathons stay absent
- [ ] List Ocharo's subscriptions after SL9 → one active, `ocharo-events`.
- [ ] Read a dev Processed card → no stats footer; hover lists each pass.
  - the provider mark's hover lists each pass; a language pill with its icon sits in the top pills
- [ ] Read dev cards with a long title → the blur starts 2rem above text.
  - on a Posts card and a Processed card; nothing of the blur shows higher
- [ ] Click a dev Processed card's body → its post page opens.
  - the ↗ button, the provider hover and the unsure pill still work
- [ ] Open a dev post with no extraction → no Extraction section.
- [ ] Narrow a dev post page to phone width → sections stack, no overflow.
- [ ] Read a dev processed post's API with a tenant key → 200, 404 or 403.
  - `api/sources/{id}/processed/{postId}`: own source 200, another tenant's 404, a key without `posts:read` 403
- [ ] Click a dev place's Yandex and Google icons → each opens its map.
  - each searches the place text; the card does not open
- [ ] Narrow the console to phone width → bottom bar and More sheet show.
  - no drawer
- [ ] Open a page on a phone → the top bar holds mark, title, profile.
- [ ] Start both local lanes from one image → each answers healthy.
- [ ] Open a source's Overview → Attention and Categories lead it.
- [ ] Tap a grid day on a phone → its card opens the Runs tab.
- [ ] Pin the Posts filter bar → 12 px above and below it.
- [ ] Run a multi-category Post Preview Capture → each category recorded.
- [ ] Run `pipelines unpause-host` on a paused host → its pause lifts.
- [ ] Read sources with a tenant key → unshared pool sources stay hidden.
- [ ] Call the AI API with a tenant key → it is refused.
- [ ] Run `pipelines` run control and cron on dev → each verb answers.
- [ ] Open a dev source's header → its next run reads due or late.
- [ ] Open the console pages on dev → pills render on `InertPill` variants.

## v0.6

### Re-registration

- [ ] Re-register the other readers, Telegram and Instagram included, once v0.4's reference sweep leaves them clean
  (developer, 2026-12-10)

## Console

| Item | Type | Notes |
|---|---|---|
| Instagram Capture stage controls | feature | Phase 1: expose the adapter's supported Capture operation and cadence in the generic pipeline overview. Current stage cards cover only Post Preview Capture, Post FollowUp Capture and Post Content Processing; Instagram has neither a preview catalog nor a follow-up step, so the two capture cards cannot collect it. Source Settings already offers working Capture now. The engine accepts `kind=capture` schedules through pipeline updates; the generic stage-settings API/UI must expose that supported path without inventing a catalog or treating Post Content Processing as collection. |
| Console UI extraction | engineering | once each look is approved: the knob button, the photo gallery, the pipeline step flow, the sparkline bar readout, option tiles with pending values, scroll edges |
| Unbounded console lists | engineering | window the posts grid, which loads on scroll with no cap; page Subjects by cursor past the first 100 |
| Post card composition | engineering | review date layout first, then isolate the card from list state and adopt the SDK primitives that preserve card links and controls |
| Adaptive pagination in the frontend SDK | engineering | extract the cursor loader and scroll-velocity prefetch after reviewing both SCFD views. Reuse the SDK virtual windowing, test slow networks and keyboard navigation, and expose page-size bounds to consumers. |
| Afisha publisher category coverage | feature | review categories beyond Fashion, Exhibitions and Concerts against saved publisher evidence. Keep publisher category, event timing and Post FollowUp Capture section available as facets. |
| Manual source-image refresh | feature | operator action for selected sources or all sources. Check previously collected posts for missing, unavailable or outdated media. Respect source pacing, keep stable file references, and report checked, updated and failed counts. Run on demand. |
| Listing Posts filters | feature | extend the OLX room-count pilot with rent or sale, property type, district and price. Price comparisons use a known currency and billing period. The listing integration lane owns those additions. |
| Listing price conversion | feature | Start with a minimal USD conversion API using Haven's exchange-rate approach. Return the source amount, source currency, USD estimate and rate timestamp. Persist the original price and billing period for display and review. |
| Stated apartment availability | feature | Capture or extract the explicit move-in day and quote the supporting wording. Expose it to both listing galleries when present. Keep publication and first Post FollowUp Capture in their own fields. |
| Publisher logo sync | engineering | Two analyses queued after the required logo (declare uploads it once, on the first insert only). Logo change detection: compare the declared logo's SHA-256 with the stored file's, upload a changed one, then attach the new file and detach the old one through the Files references broker. An id-to-URL mapping: turn a `logoFileId` into a public URL with no per-request Files call, so the console and consumers read it without a round trip. |
| Extract shared pipeline tooling to the SDKs | engineering | validate the stage and run contracts with SCFD and Haven. Move common scheduling, queue and audit contracts into the backend SDK. Move the stage flow, live run monitor and history into the frontend SDK. Keep adapter plans and settings in the apps. |
| Extract the photo gallery to the frontend SDK | engineering | move the preview grid and overflow tile alongside the shared lightbox after reviewing SCFD and Haven together. |
| Full Runs history | feature | the source's Runs tab shows the latest 50 runs per pipeline |
| Browsing state in the URL | feature | search, filters, collapse and scroll live in the console session only, so a link or reload loses them |
| Never-run and unscheduled sources on the Sources page | feature | the source page's switches no longer say "no Post FollowUp Capture yet" or "not scheduled" (developer, 2026-11-27: "just chart is enough"); the Sources grid gets sort and filters that surface sources never collected and sources with no schedule, where sources are compared |
| Custom post-publisher glyph | feature | the shared Publisher glyph is provisional |
| Pipelines in the sidebar or the operator menu | decision | the console lists Pipelines in the sidebar; console decision #42 puts it in the operator menu · needs the developer |
| Map pins for processed places | feature | a processed event's or listing's place opens as a Yandex Maps pin and a Google Maps pin; a place neither search resolves is flagged on the card and queued for the custom locations list; resolution comes from the shared WoD Locations domain (wod-ws `docs/platform-apps.md` #18), never a console-only geocoder · the links shipped 2026-11-20 as the fe sdk `domain/maps` `MapLinks` (a search on the place text, no geocoding); the links now show in the console beside every place; the unresolved flag and the custom list wait for Locations |
| Evidence for every extracted field | feature | the processed post page quotes evidence only for dates, prices, registration and a listing's price and terms; the extraction answer stores none for name, place, format, access and status, so their rows show no quote. Add evidence spans to those fields in both extraction prompts, then the page shows them |
| Console cards in light theme and at phone width | engineering | the 2026-11-20 card round (content-anchored blur, md pills, ↗ on Processed cards, the provider pill, the processed post page) was checked in dark theme at desktop width, and the page also at 390 px over the demo client; light theme and the dev host remain |
| Available page lead | fix | the page shows its route description and the panel's own lead line, two lines saying the same; keep one |
| Pipeline run notifications over SignalR | feature | push run start, progress and finish to the console so the header's run control flips without polling, show when a running run may finish (ETA) next to "Running", and make delivery reliable (reconnect, catch-up of missed events) · the backend feed landed (2026-12-12, uncommitted): `084-run-change-notify`, `IRunChangeFeed`, the `/hubs/scfd` hub with `RunChanged` and `RunsResync` hints (`contract.md` § Run feed); remaining: the console swaps its polling for the hub at `ContentSourceRunsTab.vue:160`, `ContentSourceOverviewTab.vue:64` and `UseContentSourcePostPages.ts:243`, and the ETA |
| Run progress on the run switch | feature | the source header's run switch says only "Running" while a run lasts; add a timer of the elapsed time or a progress bar of the pipeline's progress (steps done of planned) to that switch (developer, 2026-11-27) · live updates ride on the SignalR notifications above |
| Run page | feature | a routed page per run (`/runs/{id}`): the whole log of what happened, each pipeline run in it with its steps, counts and failures, live over SignalR while it runs; the source's Runs tab and the run switch link to it (developer, 2026-11-27) |

## Events integration

Picks for `system/sessions/events-integration` in wod-ws (P1 = this goal, P2 = after it).

| Item | Type | Notes |
|---|---|---|
| Deliver a late image copy's file id | feature | the source-asset worker copies a post's images after the post is stored, and `wod.event.v1` fills `media[].fileRef` only when a page is pulled, so an event pulled before its copy carries `fileRef: null` until the post's next event; emit a delivery update when a copy completes, so subscribers get the id without waiting |
| Remaining `wod.event.v1` fields | feature | events-integration #18, P2: certainty, time zone, occurrences, participation, contact ownership, structured place and country, offer kinds, series; `kind` is the `extract-event` format (`eventKind`), and no relevance verdict rides along |
| Issuer per environment | docs | events-integration #17, P1: dev trusts Ocharo's Identity (#4); a separate SCFD issuer comes later |
| Operating controls past v0.1 | feature | events-integration #33, P2: request allowance reserved in transport, retention purge that emits the reserved `post.purged`, freshness and consumer-lag readout, resync control, backup/restore test |
| Console iteration 2 | feature | events-integration #32, #33, #37, #45: the client's sign-in with Sources and Following; Home's questions; the Subscribers page's design; a source's AI card and outgoing-server line once they exist |
| Account name in the bar | engineering | fe sdk `AppFrame` 0.0.45: `AccountMenu`'s trigger shows initials only, with no prop for the name beside them; the fe sdk lane owns it |
| Capture view and branch sources | feature | a post's "See the capture" needs a route that shows a stored capture; a store's branch needs a `branch` source family, which the console's icon map already names |
| First NuGet and npm publish | engineering | events-integration #15, P2: Events keeps its own wire reader (#43), so no consumer waits; paused until extraction (developer, 2026-12-11); needs `PUBLISH_PACKAGES` |
| Afisha intake | policy | events-integration #32, #50: public category and article pages inside `robots.txt`, paced; internal use only; each item credits Afisha by its external link |
| Afisha participation readings | feature | events-integration #18, P2: participation routes instead of `schemaOrg.afisha` evidence |
| Events' recorded copies hold `wantsAi` | engineering | `wod-sdk-beta.events` holds recorded copies of the golden pages with the old `wantsAi`; the wire carries no such flag now, so the next contract sync drops it (`tests/Contract/contract.md` § Copying the pages) |

## Features

| Feature | State | Spec |
|---|---|---|
| Pipelines, steps and runs | shipped v0.1 | — |
| Posts, dedup and deletion checks | shipped v0.1 | — |
| Pull delivery | shipped v0.1 | — |
| Console | shipped v0.1 | — |
| Webhook delivery | planned | — |
| Link intake and manual entries | planned | — |
| AI extraction tiers | partial v0.2: Layer 1 `post-tags` (iteration 10) and Layer 2 `extract-event` · `extract-listing` (iteration 11) | `development/post-tags.md` · `development/extraction.md` |
| Subject layer: subject types over the collector | partial v0.2: events and listings resolved from extraction answers (iteration 12); subject reads and the subject change feed (iteration 13); the `fe-scfd` mirror and the console's Subjects page (2026-11-19); per-subscription routing of subject events (S09) remains | `development/subjects.md` · wod-ws `ideas/scfd-entity-model.md` |

## Specced next

ChatGPT builds these in the pull order of wod-ws `system/sessions/events-integration/tasks/tasks.md`; each row's spec is its id in the named file there. Delete a row when it ships, with any older row it covers.

| Item | Type | Notes |
|---|---|---|
| S38 Decide what the marketplace collectors keep about people | decision | spec in `tasks-scfd.md` · needs the developer |
| Craftfair challenge-detector posture | decision | `GenericChallengeDetector` reads Craftfair's complete 200 listing as `javascript_interstitial` because Cloudflare's passive JS-detection script is on the page; the detector changes only on the developer's posture call (#50), before S18 runs Craftfair · needs the developer |
| S18 Run Craftfair for Ocharo after its challenge posture call | product | spec in `tasks-scfd.md`; ANONS, Uzexpocentre and CAEx run on dev on schedule (v0.2) |
| E19 Let a subscriber list its tenant's subscriptions | feature | spec in `tasks-events-path.md` |
| S19 Read trade-fair edition pages (TITF, Texworld, TFT Expo) | feature | spec in `tasks-scfd.md` |
| S20 Keep one size of each Afisha picture | fix | spec in `tasks-scfd.md`; a generic de-dup by `PostMedia.Hash` and a posts list that counts distinct pictures go with it |
| S12 Record each subscription's pull lag | feature | spec in `tasks-scfd.md` |
| S22 Read Hunarmand association calls | feature | spec in `tasks-scfd.md` |
| S23 Read regional tourism news on gov.uz | feature | spec in `tasks-scfd.md` |
| S26 Read iTicket and ShowGo event listings | feature | spec in `tasks-scfd.md` |
| S28 Let adapters declare each section's topic | engineering | spec in `tasks-scfd.md` |
| S29 Show an event's place on cards and the post page | feature | spec in `tasks-scfd.md` |
| S30 Event timing and an event-date sort for every source | feature | spec in `tasks-scfd.md` |
| S31 Give Ocharo a client view with Sources and Following | feature | spec in `tasks-scfd.md` |
| S32 Let an operator grant a restricted source | feature | spec in `tasks-scfd.md` |
| S34 Drop IP-lease pools and CAPTCHA solving from the image | engineering | spec in `tasks-scfd.md` |

## Sources

| Item | Type | Notes |
|---|---|---|
| Verify which registry may write a publisher across independent deployments | design | Revisit before independently distributed registries share a writable database. [v0.4](version-track/v0.4/upsert-range.md#publisher-key-ownership) trusts the publisher key. Evaluate a trusted registry identity, guarded writes and readback, and backfill for legacy rows. Test a conflicting package loaded alone on a later startup. |
| Archive and clean up data from unregistered source packages | design | Define retention and restoration per registry. Preview affected rows, preserve shared references and history, and require an explicit cleanup operation. [Startup](version-track/v0.4/upsert-range.md#registry-ownership) leaves stored data untouched when a package is absent. |
| Shared company catalog | design | Give companies a separate repository for stable identities, websites, metadata and brand assets. SCFD registries draw logos from it. Other products can consume the company records directly. |
| Storage-neutral publisher entities | design | Analyze a shared publisher interface for consumers that need common entity behavior. Each consumer can map the publisher spec to its own entity and choose how to store or reference the logo. SCFD uses its file ID in v0.4. |
| ANONS JavaScript challenge | engineering | 2026-11-20 08:28 UTC, at 6 pages and a 30 s pace, 1 of 6 requests read as `javascript_interstitial` (`fetch_outcome` challenge); the lane paused 15 min as designed and 2 new posts were captured. First check whether it is a real challenge or the detector's false positive (as with Craftfair's complete 200 listing), then measure a week's rate and lower pages or pace if it repeats; never solve or bypass a challenge |
| Instagram Phase 1 target acceptance | product | the collector ships in v0.2.12 and local capture/deduplication passed. After the shared Ocharo AI/delivery work closes, configure the test connection on `harvest-dev`, register approved publisher profiles, enable chosen table-managed schedules and verify scheduled capture through filtered delivery to Events/Desk. Production requires a separate account and grant. See [Instagram operation and readiness](../deployment/instagram.md#integration-boundary-and-phase-1-acceptance). |
| Ocharo Identity on the source host | feature | operator email sign-in passes on the local console; the phone/code round trip, role review, sign-out and restart checks remain |
| OLX image size | feature | OLX's unsized photo URL serves about 525 px wide JPEGs, about 52 KB each (3 copies on harvest-prod, 2026-11-21); request `;s=1280x960` in the OLX reader when Haven's UI needs larger photos, about 3-4× the bytes |
| OLX phone reveal | decision | not built (#17, 2026-11-21). OLX reveals a phone through its friction gate (`friction.olxgroup.com` challenge → token → `limited-phones`), which escalates `delay` → `recaptcha_v2_checkbox` → `blocked` after about 20 reveals per window (Haven history). Revealing in volume would mean solving reCAPTCHA v2 to defeat a control against bulk phone collecting, and the building agent declines that; auto mode refused even the read-only probe. The `TwoCaptchaSolver` stays uncalled. Route chosen by the developer, 2026-11-21: only phones the seller published (display name, title, text, attributes, `tel:` links) go into `contacts` as E.164 plain text through `e164-and-email@3`; a count on 180 stored OLX posts found them in 29 (27 in the display name). Delivering contacts to Haven is a separate call |
| Configured providers | feature | supply approved credentials and origins, then verify one real source protocol; a dedicated outgoing server per source is allowed, rotating proxy pools are not built (events-integration #50) |
| ORE library | engineering | v0.4 or v0.5 (developer, 2026-12-03). Repo `wod-sdk-beta.ore`. Packages `WoD.Sdk.Beta.Be.Ore.{Abstractions,Module,Testing}` cover the fetch, challenge and render seams, the fetch handler, host gate, robots and proxy routing, their fakes and conformance. Before it moves: the `cf-mitigated` lane lands, and SCFD's step outcomes and host permission strings leave `FetchOutcome` and `IFetchHostRepository`. Order: reshape in SCFD → move → release → SCFD re-pins via `OreSdkVersion` |
| Browser rendering | decision | after the ORE library; replaces the Playwright companion, and iTicket waits on it. The browser repo turns stealth, humanize and the interstitial wait on by default, while SCFD never bypasses a challenge: bind it with all three off (proposed). The browser repo needs its create-library phases and a response-capture filter first |
| ICS recurrence expansion and oEmbed | feature | recurrence masters and OpenGraph metadata work; expansion and secondary fetches remain separate |
| Broader date and language rules | feature | current text dates cover ISO and DD.MM.YYYY; unresolved text stays unresolved |
| Hunarmand bot check | decision | 2026-11-21: hunarmandlar.uz (`hunarmand/association-calls`) and craftfair.uz answer a captcha or a JavaScript interstitial on dev, so both hosts pause; never bypassed. A dedicated outgoing server per source is allowed, rotating proxies are not |
| Zero-post sitemap seeds | feature | 2026-11-21: texworld-apparel.uz, emkp.org and visituzbek.uz hold 0 posts after their sitemap runs at `MaxPages` 5; seed an events page or let the site reader follow event paths first |
| Category search and subscription across post sources | feature | today a consumer lists the internal categories of each post source it includes; let it search categories and subscribe to them across post sources (developer, 2026-12-09) |
| Select source packages per host or deployment | engineering | Decide whether a deployment needs to restrict which packages a host loads. During the [rewrite](version-track/v0.4/v0.4.md#iteration-22--scfd-store-repositories-and-sync), both installed packages seed metadata on every host. Pipeline switches control execution. |
| Register the other sources again | engineering | Wait until after the rewrite and at least one clean week for OLX and Afisha (developer, 2026-12-09). Restore each reader with its broker, [catalog entry](../development/source-catalog.md#registered-sources) and [registry package](version-track/v0.4/upsert-range.md#sources-without-a-package). Verify the stored key on a copy first. At v0.4 cutover use committed source IDs and preserve operator switches. Operators can enable previously disabled keys in the console. |

## Engine

| Item | Type | Notes |
|---|---|---|
| Retire legacy paths | decision | `WorkKind.Capture` (52 references, documented as legacy), rental terms v1 registered beside v2, and the undeployed `Scfd.RealEstate.Api`: retire or keep each |
| Backend structure | engineering | split the files past 500 lines (`ScfdEngine`, `PipelinesVerb`, `ModuleRegistrationBroker`, `SubjectResolver`); move the rule logic out of `packages/Abstractions` into a rules package |
| Subject read repository | engineering | `PostgresSubjectReadRepository` is a second repository over the subject aggregate, and conventions constructs § Repository allows one per aggregate root: fold it into `PostgresSubjectRepository`, or make it a named read model |
| Lease queues → SDK messaging | engineering | the engine's SKIP LOCKED claims, post work and the subject worker onto the be SDK's claim repository |
| Pipeline tooling → SDK | engineering | the schedule calculator, queue claim, step trace and auto-off; its own Adoption version, validated on Haven first |
| Backend test gaps | engineering | the subject worker, post search and selector store have no tests |
| xunit v3 for the conformance skips | engineering | when core moves to xunit v3 (core and SCFD are both on xunit 2.9.2 now), `Assert.Skip` replaces the custom skip sink in `tests/Scfd.Tests.Conformance/Skipping/` (ana, 2026-12-06) |
| Repository boundary | engineering | the read projections break the layer rules (broker composes repositories and never holds a query; a read projection must not leave the repository). Static repository methods that return a projection to a broker (`LinkReadProjection`, `SubscriptionReadProjection`, `RunReadProjection`, the duplicate pair, the Preview pair, `SubscriptionEventReadProjection`) map it to a model, entity or value before returning; queries held by a broker, lookup or verb (`ProcessedReadProjection`, `EventMatchReadProjection`, the `AssetsVerb` pair) move into a repository that returns a model; `AttemptKey` is classified by constructs.md (a composite key is a value object), its shape reported before renaming. Size stop: report first if it touches more than ~12 non-test files or any public API. Queued after the Scfd.Sources rename and restructure (ana, 2026-12-06) |
| Seed a running image for the client conformance suites | engineering | waits on the startup registry-sync design (v0.4 § Left for the later build): a case that declares a source through `IContentSourceDeclarer` is skipped while `CONFORMANCE_BASE_URL` is set, because sources are declared in code and no route seeds an image; once the sync exists, give the client fixtures a declarer that reaches it and drop `tests/Scfd.Tests.Conformance/Skipping` |
| Requeue an item whose step has no broker | engineering | 2026-11-21: an older release deployed after a newer one ran for about 3 minutes and failed 6 Telegram page items with "No broker is registered for the frozen step" (`ScfdEngine.cs`, the frozen-step broker lookup); requeue it for a minute instead, and fail it only past the run's time limit |
| AI processing as an operator switch | engineering | remove selector demand (`IPostExtractionDemand`'s selector implementation `SelectorPostExtractionDemand`, `SubscriptionSelectorConfiguration`) and `Scfd:Processing:Extraction:Wanted`; operators alone turn sources, categories and AI passes on (decisions.md, 2026-11-28; decided, not built) |
| Subject-type architecture | feature | a basic collector (sources, pipelines, posts) with subject-type modules on top, each with its own logic: events link recurring editions, marketplace dedups and researches prices, news gets its own components; other source wrappers may feed it too (developer, 2026-11-18: "we need entity type based architecture and we'll break it down as such later"). Deadline 2026-11-30, wod-ws `pln-tasks.md` `app-t-010`. Build plan in wod-ws `ideas/scfd-entity-model.md`: step A shipped in v0.2 iteration 10 — the Layer 1 `post-tags` pass, the IAB 3.1 taxonomy, tags written back as revisions, unsure flags and the `scfd:post:` eval subject (`development/post-tags.md`); step B shipped in iteration 11 — Layer 2 `extract-event` and `extract-listing`, gated by
wanted (subject type, domain) pairs until the selector supplies demand, evidence-checked into `scfd.post_extractions`
(`development/extraction.md`); step C shipped in iteration 12 — the subject layer: events with occurrences, cadence and a
predicted next run, listings with offers across authors and sites, role-bound relations, unsure flags, merge and split
(`development/subjects.md`); step D shipped in iteration 13 — `ISubjectsBroker` (search with years, a subject's timeline,
its posts per year from every source, the calendar) and the subject change feed `scfd.subject_events` under
`api/subjects`; step E (evals) remains |
| Per-subscription routing of subject events (S09) | feature | a subscription chooses posts, subjects or both; event records, editions, cadence, prediction, subscriber reads and the subject change feed shipped in v0.2 iterations 12 and 13 (`development/subjects.md`) |
| Subject change feed retention | engineering | `scfd.subject_events` keeps every row; decide a retention window with the subscription log's and prune old rows, keeping cursors within retention replayable |
| Change feed lag on the deployed server | engineering | measure the oldest open write transaction's age against the feed's lag. Unverified: the production effect is an inference from the test reproduction (commit 57ccced0) |
| Split AI processing per subject type | engineering | after the AI layer is reliable and refined to what Ocharo needs: close this lane, write a prompt for a separate chat, and that chat moves AI processing out as separate tasks, or into separate SCFD versions per subject type (events, listings, news) (developer, 2026-11-19: "once we are make ai integration reliable, refine as much as ocharo needs - we'll close it, prep a prompt for a separate chat, and it will work on extracting ai processing as separate tasks or just completely separate versions of scfd - one for events, one for listings, one for news etc"). Gate: Ocharo's shadow week read and its subscription selector serving; starts from `development/ai-operations.md` and the subject-type architecture row |
| AI evals and stats console pages | feature | console pages for eval sets, runs and reports (`api/ai/evals/*`), and for AI stats: answers by status, subject type and domain, flags, cost and latency over time, per use case and model, from `post-tags report`, `extract report` and the inference log. Built by a separate SCFD orchestrator, not under the Ocharo one (developer, 2026-11-19: "we'll need evals and stats pages in scfd next - since we are working under ocharo orchestrator chat, that will be build with separate scfd orchestrator"). Starts from `development/ai-operations.md` and v0.2 iteration 20's console pages |
| Native structured output for the extraction schemas | engineering | `extract-event` and `extract-listing` schemas exceed Anthropic's structured-output grammar ("compiled grammar is too large"), so AI `10.0.4-beta`+ sends them in the instructions and SCFD repairs out-of-list values (`AnswerNormalizer`, `CheckEnums` false). It works, at a few extra tokens per call and with no provider-enforced enums. Fix: fewer nullable union fields or a split schema, until the provider takes it natively; then measure answer validity against the fallback (developer, 2026-11-19: "add this to the backlog, we'll try to fix later"). Not blocking Ocharo · v0.2's task "Ability to run both extraction schemas as native structured output" waits in the [v0.4 group](#v04--carried-from-v02) |
| Resumable historical backfill for feed sources | feature | deferred; shared policy for Instagram and later Telegram, persisted per feed in tables. The admin explicitly enables backfill and chooses the oldest post publication date; initialize it to three calendar months before activation and persist that fixed cutoff. No hardcoded two-year or other history-duration ceiling. Save captured posts and continuation checkpoints durably across runs/restarts; batch budgets preserve unfinished progress. A separate service prioritizes feeds and dispatches small background batches under shared quotas, backoff and pause controls, independently of recent collection. Report cutoff reached, provider history exhausted and interrupted/incomplete coverage distinctly. AI owns event-date extraction and recurrence. |
| Adaptive scheduling and batch sizing | feature | tune each stage from content volume, queue age, yield and refusals. Respect operator bounds and shared host budgets. Store each decision in the run audit. Current adaptive schedules use their minimum interval. |
| Full-sweep absence inference | feature | current deletion evidence comes from direct known-link checks |
| Per-request budget enforcement within a step | engineering | current request/byte budgets stop at step boundaries, including robots and redirect usage |
| Consumer JSON Schema registration and validation | feature | deterministic event projection is available; arbitrary schema validation remains separate |
| Versioned source schemas and immutable readings | feature | native `extras.source` snapshots are inspectable; schema enforcement and mapping history remain separate |
| Availability attempt history and forced per-link checks | feature | link observations are exposed; failed attempts and source-aware HTTP 200/soft-deletion checks remain separate |
| Contact ownership and participation evidence | feature | normalized phones/emails retain raw text; owner, purpose and evidence spans need a richer contract |
| `IAccount` | engineering | an identity on one platform (`Key`, `PlatformKey`, `Name`, `Url`), for `to-extract/platforms`; deferred because the content source covers SCFD's need for the feed or channel itself (developer, 2026-12-12) |
| Source layout guard | feature | later version (developer, 2026-11-29). A reader that cannot find a required field (its CSS selector or parse rule) shuts the whole source down, and a Needs attention row names the source until the reader is fixed, so no half-read posts land. Two triggers: (1) the share of recently collected posts that carry every required field falls below a threshold; (2) a periodic re-check fetches one or more recent posts that once passed every field: they still pass → false positive, the source keeps running; they fail too → a real layout change (a site's layout change usually breaks old posts as well), the source shuts down. Today pipeline auto-off (`PipelineAutoOff`) stops a pipeline only after 10 failed runs in a row, and an HTTP 200 page with missing fields counts as healthy. |
| Strict enum input leftovers | engineering | The request enums (the source family, the pipeline AI switch, the capture envelope's kind and tiers run, the capture role, the real-estate `transaction` query) refuse comma lists and numbers since be sdk 11.0.4-beta, and `StrictEnumInputEndpointTests` pins them. Stored documents read through core's JSON preset stay lenient on purpose: a tolerant reader keeps old rows readable. Open: three stored-text reads accept numbers and comma lists and throw on an unknown value — the link's last outcome (`Enum.Parse<LinkSignal>`, `ModulePostBroker.Query.cs`), the challenge kind (`Enum.Parse<ChallengeKind>`, `ModuleRunBroker.cs`) and the AI error text (`AiFailureReason` through `Stored<TEnum>`, `ModuleContentSourceOverviewBroker.Processed.cs`). Also noted: the operator CLI inputs `subscriptions --set` and `sources catalog --state` accepting combined names; at dc168be9 the code reads as rejecting them (`EnumNameListConverter` on the selector's two enum lists, the letters-only guard in `ContentSourcesVerb`), so reproduce before changing either. Core's own gaps (minimal APIs, `[Flags]` query values, enum dictionary keys such as `?d[key]=value`) do not touch SCFD: its hosts have no minimal API, no `[Flags]` enum and no enum-keyed request dictionary |
| Re-analyse the name ECA | engineering | "ECA" (External Content Access) was chosen "for now" (developer, 2026-12-12): decide the final name before any `WoD.Sdk.Beta.Be.Eca.*` id is published; it touches `to-extract/eca`, the ids, `Eca.Tests.*` and the docs |
| Publisher logo checks into the Files test kit | engineering | move the logo rules of `ContentPublisherSpecChecks` (content within `ContentPublisherConstants.MaxLogoSizeBytes`, content type `image/svg+xml`, and new: the content parses as SVG, since one byte labeled `image/svg+xml` passes today) into the Files SDK's test kit `WoD.Sdk.Beta.Be.Files.Testing` (repo `wod-sdk-beta.files`) as a file-content check, then call it from the ECA test kit; move the adapter-side SVG parse in `tests/ScfdAdapters.Tests.Unit/ContentPublishers/ContentPublisherLogoResourcesTests.cs` with it (developer, 2026-12-14) |
| Core snake_case key pattern end anchor | engineering | core change loop: core's `KeyConstants.SnakeCasePattern` ends in `$`, which also matches before a final `\n`; change it to `\z` in core with a trailing-newline test, then move the `BackendSdkVersion` pin here (developer, 2026-12-14) |
| Re-analyse the name OMD | engineering | "OMD" (Organization Master Data) was chosen "for now" (developer, 2026-12-12): decide the final name before `WoD.Sdk.Beta.Be.Omd.Abstractions` is published; it touches `to-extract/omd`, the id, the namespace and the docs |
| Persons and `IParty` | engineering | deferred (developer, 2026-12-12): SCFD needs no persons now, so OMD dropped `IParty`, and `IOrganization` and `IBrand` carry `OrganizationKey`. Bring back `IParty` (a person or an organization), `IPerson`, `IMembership` and a brand owned by either once a product needs a person (`to-extract/omd/omd.md` § Later) |

## Languages

| Item | Type | Notes |
|---|---|---|
| Languages SCFD supports | research | developer, 2026-11-29: list every language SCFD needs, plus the languages customers across Central Asia need (start from Uzbek in Latin and Cyrillic, Russian, Kazakh, Kyrgyz, Tajik, Turkmen, Karakalpak and English). Feeds the translation layer below. Research, 2026-11-30 (the full report is lost): tier 1 is `ru`, `uz-Latn` and `uz-Cyrl`, plus `en` for the UI, with language detected per post; tier 2 is `kk`, `ky`, `tg`; tier 3 is `kaa`, `tk`. Uzbek Cyrillic stays in everyday use. Google has no Uzbek Cyrillic or Karakalpak option; DeepL and LLM quality are unverified. |
| Translation layer | feature | after the language list: a translations part in the w2 SDK (shared by every product) and an SCFD translations component, so customers in each country get SCFD in their language. Source labels already carry the source's languages plus English (w2 `reference-data.md`). |

## Delivery

| Item | Type | Notes |
|---|---|---|
| Webhook push | feature | waits on the core durable dispatcher |

## Release

| Item | Type | Notes |
|---|---|---|
| Move the SCFD analysis into `engineering/research/` | engineering | after a pass that strips personal and host facts |

## Brand

| Item | Type | Notes |
|---|---|---|
| Deployment cut-over to the SCFD name | engineering | the repository, NuGet ids, npm package and namespaces are renamed (1b0d73d, 46515ea); the deployment keeps `harvest`: Wheelhouse product and service `harvest`, image `…/harvest`, Identity resource and permission namespace `harvest`, `/var/lib/harvest/keys` |
| Redesign the SCFD logo | product | Deferred. The user rejected the draft on 2026-11-09. Review new concepts before replacing the logo and its icon exports. |

## Naming follow-ups

| Item | Type | Notes |
|---|---|---|
| Rename the boolean AI answer keys | engineering | `noAgents`, `urgent` and the ask's `negotiable` in the listing answer, `primary` in the post tags answer (`PostTagsDomain.Primary`, stored as `post_tags.domains[].primary`) and the `YearInferred` evidence the search prompt sends take their predicate names, and the event answer's `relation.changes` (`SubjectRelation.Updates`, flagged as `relation.changes`) becomes `updates`, with the next prompt revision plus an eval run. |
| Rename `post.changed`, `offers[].free` and `titles[].machine` | engineering | One contract rename coordinated with wod-sdk-beta.events and 10x-ven-haven, which read them. Their recorded SCFD fixtures keep the other old names until recorded again. |

## One product

Decisions of the merge (v0.2 iteration 1) and what they leave.

| Item | Type | Notes |
|---|---|---|
| Names of the source projects | engineering | The SCFD rename moved the readers to `WoD.Sdk.Beta.Be.ScfdAdapters.*`; whether they take another name stays open. |
| One test project per tier | engineering | `ScfdAdapters.Tests.{Unit,Integration}` and `ScfdSources.Tests.E2E` sit beside `Scfd.Tests.*`; folding them into one project per tier needs no behaviour change |
| `Scfd:Sources:Audience` | question | `public` existed for an image without the readers; one image now always carries them, so the switch only hides the Ocharo routes; keep or drop is a behaviour question for the developer |
| Drop the SignalR Redis security pin | engineering | the transitive `Microsoft.AspNetCore.SignalR.StackExchangeRedis` 11.0.0 pin (GHSA-wr8v-9x5q-ggcm) in `Directory.Packages.props` is redundant: the pinned be sdk `11.0.5-beta` brings 11.0.0 itself (its nuspec) |

## Code health leftovers

Carried on 2026-12-24 from the December reviews, whose files are gone; each row was read again in the code that day. Points that
give a wrong result, lose work or cost too much are in [v0.4](version-track/v0.4/v0.4.md) § Iteration 30.

| Item | Type | Notes |
|---|---|---|
| Routes and bodies shared by both HTTP sides | engineering | `RunsController`, `ApiRunBroker` and `PostsController` each hold them as literals; share them from Abstractions |
| `IScfdReadBroker` | engineering | duplicate members, a brand in the name, no `Async` suffix; fix while breaking changes are free |
| HTTP routes without a contract member | engineering | marketplaces, Ocharo and image policy; settle with the forms choice in Iteration 53 |
| Source names in the generic engine | engineering | Instagram CDN, BirBir search, Afisha deadlines and the UZS default belong in the source packages |
| Module internals read by the hosts | engineering | five `InternalsVisibleTo` entries: publish the needed types or move the application layer to `Hosting` |
| Package grain | engineering | empty and tiny projects beside a very large `Module`; `Scfd.Collection` references all of Core and ASP.NET for a few helpers |
| Store shapes | engineering | text enum columns, names off the rule, unbounded `text`, a Tashkent time-zone default, and stored documents on the wire's JSON options; change only by new migrations |
| Sync layer shapes | engineering | vector services build the coordinator's error, the binding rule exists three times, a category binding takes any `Type`, outcome types lack the `Model` suffix, test names are off the shape |
| Unused run state | engineering | `runs.is_enumeration_complete` is stored and drives nothing; Instagram's settings reach a host that composes no Instagram collector; passive section registration adds nothing |
| Small touch targets | UI | the stage label is 20 px high and the date pills reach 30 px |
| Test plumbing | tests | scalar, result and host helpers, six fake transports and two E2E tiers for one host |
| Hand-made cursors | engineering | in `Delivery` and `Subjects`, beside repeated list blocks |
| Hand-made reader helpers | engineering | JSON, number and currency helpers copied among readers: one set in `Scfd.Collection.Abstractions` |
| Times without an offset | bug | Etagi, Immo, Realt24 and Uybor read them as UTC, not Tashkent; fix with `ContentSourcePostDates.Instant` before one of them is turned on |
| Source and account identities | design | websites are typed `PlatformInstanceType.Other` and account keys are open (`real-world-model.md`) |
| `ExceptionToResult = false` | engineering | set for the whole container inside `HostConfiguration.Extensions`; move it to the top-level host setup |
| Console type names | engineering | `CatalogContentSourceState`, `StageMode` and others differ from the backend's |
| Upgrade code in the service host | engineering | move it only if `sources prepare-upgrade` stays |
| ECA and OMD extraction | engineering | ECA's layer rules live in SCFD's build files and its comments cite SCFD's documents; OMD's rules live in ECA's test kit and it has no tier of its own; `Eca.Testing` is outside the architecture tier |
| Hand-kept package inventory | docs | about seven copies drift: generate `package-registry.md` from the solution and drop the others |
| Migration tests | tests | no schema fingerprint per step, no EF-to-catalog check, no plan check of the listing-offer index; a trigger that fills logos patches every forward run; migration 091 has no rollback with rows |
| Repository tests | tests | settings not found, get-all and exists, `AutoDetectChanges = false`, boundary values, enum labels against the CHECKs; the memory repositories never run `ContentRepositoryConformance` |
| Sync tests | tests | a category failure on a database, enum conflicts, a logo's extension and hash case, error codes, an enum with an alias or an unrouted member |
| Never exercised | tests | a daily pass on two hosts, a backfill beside writers, the rollback of 103 and 104 on data, a partition lock beside a completion, equal subscribes at once, an empty public catalog over HTTP, random HTTP histories |
| Timing tests | tests | post search advances days of timers, a pacing test races the clock, four poll loops return short pages |
| Image tests | tests | favicon discovery from `link rel=icon`, the SVG skip and the 512 KiB limit (`ContentSourceAssetWorker`) |
| Inactive readers | tests | Joymee has no test of an unexpected page |
| Package declaration test | tests | `ContentPackageDeclarationTests` checks a hand-kept pair; read the host's registered declarations |
| `core-latest` and the conformance fixture | CI | one 30-minute job for every tier and no typecheck: split it like delivery; the package token is set for the whole job; `ModuleFixture` applies every migration per fixture although a template exists |
| Test names | tests | about 413 of 3,411 methods lack `_Should…_When…`, mostly in the source and adapter tiers |
| Dead links in documents | CI | no check exists; add one under `engineering/scripts` |
| Contract and package documents | docs | `contract.md` says a stored answer follows only `post.new`; `capabilities.md` (cookie jar), `deployment.md` (`fe` exports) and `subscription-selectors.md` (what `adopt` accepts) contradict the code; `contract.md` omits seams such as `IPostProcessingBroker` and says nulls are omitted, though `wod.event.v1` writes them; package READMEs and `file-references.md` miss folders; the golden change log is out of order |
| Engine and store documents | docs | `engine.md` says an empty scheduled slot queues no run, check and refresh still record one; `migrations.md` says nothing relies on `search_path` and lists old tests; `registration.md` is partly stale |
| ECA, OMD and ORE documents | docs | test-kit row, route pattern, `IsValid`, ORE's consumers and repository, the `SocialMedia.Validation` script branch, SocialMedia and OMD called NuGet packages |
| Orientation documents | docs | `architecture.md` lacks `delivery/` and `to-extract`; `blockers.md` and `sources.md` are in no index; `product/features/` is empty but routed; service hosts have no lead document; removed permission wording stays in four places |
| Product documents | docs | `context.md`'s decision log stops at 2026-12-08; rows on `--issue-key`, BirBir and the Wheelhouse registration look replaced; the glossary defines neither "content source" nor "content publisher" |
| Deployment documents | docs | `deployment.md`, `deploy.yml`, `sources.md` and `olx-source-review.md` name dead files and keys (`afisha_uz_website`, `HARVEST_API_KEY`) and Instagram as live on the deployed host; the upgrade runbook misses lanes and Wheelhouse |
| Done or replaced boxes in v0.4 | docs | tick or drop them against the code; `### Confirmed files` lists `Validation` paths that moved |
| Workspace hub files | docs | `ports.md` lists the harvest names with a port collision at 8396; `catalog.yml` says v0.2 (wod-ws) |

## Parked from the 2026-11-30 audit

Parked 2026-12-11, found before v0.4: re-check each row against the current code before acting. "Pick" is the audit
chat's recommendation, not a developer decision. Older unasked points on source categories and glossary terms were not
written down; v0.4 has since redesigned categories.

| Item | Type | Notes |
|---|---|---|
| Stray captures in the default partition | decision | Startup and the daily scrub keep three monthly partitions ahead, and skip a month `captures_default` already holds. Check `SELECT min(captured_at), max(captured_at), count(*) FROM scfd.captures_default` first; if rows are there, decide whether a migration moves them into partitions. |
| Suspended subscriptions (INTEGRATIONS-04) | decision | Writes are dropped while the contract says events accumulate: (a) accumulate (pick); (b) keep dropping, fix the docs, resync on resume. |
| Key rotation (OPERATIONS-11) | decision | `marketplace setup --rotate-key` revokes Haven's live key before Haven has the new one: (a) rotate keeps the old key until `--revoke-key`; (b) rotate stays, `--add-key` gives an overlap (pick). |
| `postedAt` zone (DOMAIN-12) | decision | Stored in UTC, so a post after 19:00 Tashkent lands on the previous day in prompts and entity windows: (a) carry the publisher's offset; (b) UTC on the wire, local date in prompts and windows (pick). |
| Unsure flags (DOMAIN-02) | decision | Open flags are never re-checked: (a) re-queue on entity create, alias or merge (pick); (b) an operator backfill only. |
| Source states (DOMAIN-05) | decision | `Unavailable`, `PreviewUnavailable`, `QuotaExhausted`, `Retired` are unreachable: (a) build Unavailable and Retired (pick); (b) delete the states. |
| Entity merge undo (DOMAIN-15) | decision | (a) a merge journal and `entities unmerge`; (b) merges stay final, a verb re-resolves posts after a split (pick). |
| Unserved delivery features (INTEGRATIONS-12) | decision | `WantsAi`, `MaxStaleness`, `WebhookUrl`, `Rules`, `DeliveryMode.Webhook/Both`: (a) remove them (pick); (b) mark each "not served". |
| Audit retention (OPERATIONS-07) | decision | Run audit tables and raw capture bodies grow forever: (a) prune `work_item`, `step_attempts`, `usage` after 90 days, keep `runs`, scrub captures by policy (pick); (b) 30 days for all. |
| Metrics (OPERATIONS-06) | decision | OTLP export is off: (a) export to the platform collector if Wheelhouse runs one (pick); (b) alert from logs. |
| Image health check (DELIVERY-01) | decision | The image needs an apt mirror only for curl: (a) a `probe` verb (pick); (b) bash `/dev/tcp`; (c) keep curl with retries and a pinned base; (d) the verb plus a chiseled base. |
| 2Captcha solver (SOURCES-16) | decision | An unused solver ships against the "no solvers" posture: (a) remove it (pick); (b) keep it behind an opt-in. |
| Wire consumers (INTEGRATIONS-09) | decision | Events and Haven hand-roll the SCFD wire: (a) adopt the data client once the packages are public (pick); (b) keep, add a Haven golden page. |
| `harvest-adapters` repo (DOCS-14) | decision | The merged repo may still run nightly crons: (a) the developer archives it after a merge notice (pick); (b) leave it. |
| Contract package logic (DOCS-19) | decision | About 1,500 lines of rules sit there against its guideline: (a) amend the guideline (pick); (b) move the logic. |
| Client broker suites (TESTS-QUALITY-07) | decision | Processing and real-estate search lack conformance suites: (a) suites and fakes; (b) Module and Client only (pick). |
| Post search route (TESTS-QUALITY-10) | decision | No production route, so E2E cases use a test controller: (a) add the route; (b) keep it internal and move the cases (pick). |
| Tenant routes and AI spend (SECURITY-04, SECURITY-01b) | decision, likely moot | Both concern tenant-registered sources; v0.4 removed containers and moves pipelines into the registries. |
| Host pauses outside the verb | engineering | `GET /api/hosts`, the kit's `listHosts` and `marketplace status` show only `host_lane` pauses, not `host_state`. |
| Joymee 304 auto-off | verify | Fixed in `v0.2.79`; whether harvest-prod runs it was never checked. |
| Fixes outside this repo | engineering | Pipelines: print docker stderr and cache all layers. Ocharo e2e smoke: still points at old names. Events: re-copy the event contract fixtures. Haven: set the SCFD scope option and treat `post.unmatched` as gone. Core SDK: console CSP option, refuse unknown host verbs, map Kestrel's 413 (answers 500), and the OpenAPI document is anonymous. |
| Post card link overlay | UI | The card's tall `::after` link block was analysed and never discussed. |
