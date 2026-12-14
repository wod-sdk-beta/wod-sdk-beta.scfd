# 08 frontend -- console app, fe-scfd kit, contracts and admin

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

Nothing was built or run. The mirror checks used throwaway scripts, not kept: they compare FE `const` value sets
with BE enums, using each enum's converter, and FE interfaces with BE records, property by property.

## Summary

- **Verdict:** healthy, with drift at the edges. Routes, verbs, query names, request bodies and all 60+ enum value sets match the
  backend. The content-source rename is clean on the wire. There is no `any`, and the demo runs through the real kit decoders.
- **Top risk 1 (08-1):** registering a subscriber whose name has a space fails every time on the real API. The console sends the
  display name as the slug, and the demo accepts any slug, so the defect never shows there.
- **Top risk 2 (08-6):** the session polls every 5 s with one `GET /api/runs` per pipeline. The data convention forbids polling, and
  the open v0.4 swap task does not name this, the main poll.
- **Top risk 3 (08-7):** the mirror declares fields the backend never sends (`availableFrom` ×2, posts `space`, `ListingMoney.basis`),
  and UI paths depend on them. Only synthetic test data exercises them. Separately, compatibility branches for "a server that
  predates" these fields remain (08-8).
- **Tests:** 655 tests and good panel coverage. Gaps: there is no contract-conformance test between the mirror and the backend
  models, no `createSubjectsClient` test, and no router-path test of the filter address.

## Confirmed defects

### 08-1 (medium) · fe-scfd admin + B Module: "Register subscriber" sends the display name as the slug
- Status: open at HEAD `0401a774`.
- **Where:** [`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L822) calls `api.registerTenant({ slug: name, name })`. The form
  at [`SubscribersPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L149) asks only for a "New subscriber name" (placeholder `events`).
- **Backend rule:** [`RegistrationRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationRules.cs#L27-L33) trims and lowercases the slug, then requires
  `^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$` ([L324-L325](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationRules.cs#L324-L325)). [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L91) applies it.
- **Reproduction:**
  1. Sign in as an operator against `Scfd.Api` and open Subscribers.
  2. Register "Ocharo Events". The request is `POST /api/tenants {slug:"Ocharo Events", name:"Ocharo Events"}`.
  3. The API answers 400 "The slug must be 1–63 lowercase letters, digits and inner hyphens."
  4. Any space, dot, apostrophe or non-Latin letter fails the same way.
- **Why nothing catches it:** the demo stores `String(body.slug)` unchecked ([`CreateDemoScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/integration/demo/CreateDemoScfdClient.ts#L1718)),
  and `SubscribersPanel.test.ts` mocks `registerTenant`.
- **Fix:** derive the slug in one place. The registration takes the name, the backend derives the slug from it (lowercase, every
  non-alphanumeric run becomes `-`, ends trimmed, at most 63 characters), and the API returns it. The console sends only the name and
  shows the stored slug, as it already does in the list ([`SubscribersPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L128)).

### 08-2 (low) · apps/web shell + fe-scfd admin: a raw post's trail never names the post
- Status: open at HEAD `0401a774`.
- **Where:** `PostPanel.vue` never writes `session.pageTitle`. Only [`ProcessedPostPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ProcessedPostPanel.vue#L74) and [`SubjectPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubjectPanel.vue#L94) do.
  - The phone bar takes `postTitle: session.pageTitle` ([`AppLayout.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/AppLayout.vue#L146)), and `phoneTrailOf` falls back to
    `'Post'` ([`PhoneTitle.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/presentation/shell/PhoneTitle.ts#L30)).
  - The desktop trail ends in a fixed `{ label: 'Post' }` ([`AppLayout.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/AppLayout.vue#L137)), while a processed post shows its title ([L138](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/AppLayout.vue#L138)).
- **Guideline broken:** [`frontend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/frontend-guidelines.md#L107) says "a post shows the source, linked, then the post's
  title".
- **Reproduction:** `pnpm dev:demo`, width 390, open Afisha.uz › Posts › any post. The bar reads "Afisha.uz › Post", not the title
  the page heading shows ([`PostPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/PostPanel.vue#L172)).
- **Why the test misses it:** [`ConsoleTrail.test.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/tests/ConsoleTrail.test.ts#L88) passes `postTitle` directly, so the missing write is never
  exercised.
- **Fix:** `PostPanel` sets `pageTitle` from the post's title once read and clears it on unmount, as `ProcessedPostPanel` does.
  `AppLayout` uses `pageTitle` for the post crumb on both post routes.

### 08-3 (low) · fe-scfd admin: a failed tenants read shows as "No subscribers yet", and the list never refreshes
- Status: open at HEAD `0401a774`.
- **Where:** [`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L656) sets `tenants.value = tenantResult.ok ? tenantResult.value : []`. Tenants are read only in
  `initialize()` ([L638-L641](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L638-L641)). The pool refresh `load()` ([L510-L578](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L510-L578)) never reads them.
- **Effect:**
  - A failed read renders as `No subscribers yet.` ([`SubscribersPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L140)), the sidebar count disappears, and every subscription
    shows its subscriber as "Subscriber".
  - A subscriber registered in another tab never appears until a reconnect.
- **Guideline broken:** [`frontend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/frontend-guidelines.md#L663), "never that they are empty".
- **Reproduction:** stub `GET /api/tenants` to answer 500 and connect. The Subscribers card says "No subscribers yet." and has no
  Retry.
- **Fix:** make tenants a pool read with its own `ReadState`, refreshed with the pool. Show failed with Retry, as subscriptions
  already do (`SubscribersPanel.vue` `data-subscriptions-failed`).

### 08-4 (low) · fe-scfd admin: connecting has no read timeout
- Status: open at HEAD `0401a774`.
- **Where:** `initialize()` awaits `listContentSources` and `listTenants` on `controller.signal` ([`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L638-L641)) without
  `timed()`. Every refresh read does use it ([L200-L202](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L200-L202), [L517](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L517)).
- **Effect:** a hung `GET /api/tenants`, which is not even needed to connect, holds the console on the connecting screen until the
  browser gives up.
- **Guideline broken:** [`frontend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/frontend-guidelines.md#L598), "a read that hangs fails as timed out".
- **Reproduction:** a fetch stub that never resolves `/api/tenants`. `session.connecting` stays `true` and `connected` never
  becomes true.
- **Fix:** connect with `timed(controller.signal)`. Move the tenants read out of the connect gate and into the pool (see 08-3).

### 08-5 (low) · apps/web: the sign-in return URL is always `/`
- Status: open at HEAD `0401a774`.
- **Where:** [`ConsoleSession.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/ConsoleSession.vue#L45) builds `'/api/identity/sign-in?returnUrl=%2F'`. The expiry handler
  ([`UseScfdIdentity.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/application/identity/UseScfdIdentity.ts#L29-L31)) only sets a message.
- **Convention broken:** `wod-ws/conventions/development/frontend/core/mla/domains/auth/auth.md` § Session expiry: "must capture the
  return URL at expiry … restore it after sign-in".
- **Reproduction:** Identity enabled and signed out. Open `/sources/{id}/runs?day=2026-12-01`, click Sign in, sign in. The console
  opens Home.
- **Fix:** capture `router.currentRoute.fullPath` when the session expires and on a signed-out deep link, and pass it encoded as
  `returnUrl`.

## Plausible

### 08-P1 (low) · apps/web: `VITE_API_TARGET` and `VITE_HTTPS` are read only from the shell environment
- **Where:** [`web/vite.config.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/vite.config.ts#L49) · [L83](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/vite.config.ts#L83) read `process.env`. Vite does not load `.env*` files into `process.env` while it
  evaluates the config. That needs `loadEnv(mode, cwd, '')`.
- **Effect:** `VITE_API_TARGET` written into `apps/web/.env.local` would be ignored silently, and the proxy keeps `https://localhost:8400`.
- **Run to confirm:** put `VITE_API_TARGET=https://localhost:9999` in `apps/web/.env.local`, run `pnpm dev`, request `/api/system/status`
  and watch which port answers.
- **Fix:** read both through `loadEnv`.

### 08-P2 (low) · kit: the summary decoder fails the whole Overview on one unknown stage or severity
- **Where:** [`CreateScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L482-L510) rejects the entire summary if any stage `type` is outside the
  three stage kinds, or any `severityLevel` is outside warning and danger. The backend types the stage as `WorkType`
  (`B/packages/Abstractions/Sources/ContentSourceStageSummaryModel.cs`), so a legacy `capture` row would blank the Overview.
- **Run to confirm:** an integration case for a source whose pipeline still has a legacy `capture` schedule. Assert that the summary's
  stage types are all among the three kinds.
- **Fix:** if they can appear, narrow the backend type to the stage-kind enum. Otherwise drop unknown rows in the decoder instead of
  failing the read.

## Design improvements

### 08-6 (medium) · fe-scfd admin: the console polls, with one runs read per pipeline
- **Where:** [`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L1225) refreshes every 5 s while the tab is visible. Each refresh makes five pool reads ([L527-L534](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L527-L534)),
  then `loadRuns` makes one `GET /api/runs?pipelineId=` per pipeline ([L475-L478](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L475-L478), [L560](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L560)). With P pipelines that is 5+P requests per
  5 s per open tab. The overview read is the heaviest of them.
- **Convention broken:** `conventions/development/frontend/core/mla/domains/data/state-and-data.md` § Live data: "must not poll — no
  interval refetch".
- **Related:**
  - The open task at [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L637) names only three watchers. It misses this interval, the
    main poll.
  - The hub already exists at `/hubs/scfd` ([`ScfdHubServiceExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Realtime/ScfdHubServiceExtensions.cs#L15)).
- **Measure:** open the console against a lane with all sources on and count requests per minute.
- **Fix:**
  - The session subscribes to `RunChanged` and `RunsResync` and refetches the affected projection.
  - The pool reads once on open and again on focus.
  - Per-pipeline run lists become one read per source: `GET api/content-sources/{id}/runs` already exists, or a pool-wide
    latest-runs read.
  - The interval goes.

### 08-7 (medium) · fe-scfd contracts: the mirror declares four fields the backend never sends
- **The fields:**
  - `ContentSourceListingSummary.availableFrom` ([`ListingModels.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/ListingModels.ts#L18))
  - `ContentSourceListingSummary.space` (`:7`)
  - `ListingMoney.basis` (`:45`)
  - `ProcessedListingSummary.availableFrom` ([`ProcessedModels.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/ProcessedModels.ts#L138))
- **Backend side:** [`ContentSourcePostModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourcePostModel.cs#L91-L93) and [`Extraction/ListingProjection.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Extraction/ListingProjection.cs#L162) have
  none of them, and the backend has no `AvailableFrom` anywhere. Backlog item "Stated apartment availability" ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L301))
  is unbuilt.
- **UI that depends on them:**
  - The move-in pill: [`PostCardDates.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/PostCardDates.vue#L19-L32), [`ProcessedPostCard.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ProcessedPostCard.vue#L54).
  - The `/ m²` basis and space words on Posts cards: [`ListingWords.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ListingWords.ts#L88) · [L101](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ListingWords.ts#L101) · [L143-L149](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ListingWords.ts#L143-L149).
- **Effect:** on the live API these paths are dead or show less than intended. Tests feed the fields directly
  ([`ContentSourcePostsReview.test.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/tests/ContentSourcePostsReview.test.ts#L562-L605), [`ProcessedViews.test.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/tests/ProcessedViews.test.ts#L232)), so they pass.
- **Fix:** remove the four fields and their UI until the backend carries them. When the feature lands, add them to `Abstractions` and
  the mirror in the same change. Never one side alone.

### 08-8 (medium) · kit, contracts and admin: compatibility layers for "a server or client that predates"
- **Optional client methods with runtime feature detection:**
  - Methods on `ScfdClient` that every client provides are optional: `pipelineStages?`, `subjects?`, `getContentSourceAsset?`,
    `listContentSourceRuns?`, `getContentSourceSummary?`, `queryContentSourceProcessed?`, `getContentSourceProcessedPost?` and
    `listPostProcessing?` ([`CreateScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L125-L139) · [L156-L165](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L156-L165) · [L215-L231](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L215-L231)).
  - The session detects them at runtime: `canReadPostProcessing`, `canReadProcessed` and `canReadSubjects` ([`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L217-L223)).
  - The demo deletes a method to fake an old client ([`CreateDemoScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/integration/demo/CreateDemoScfdClient.ts#L1828)).
- **Optional fields the backend always sends:**
  - `RunModel.triggerType` and `isAttentionNeeded` ([`EngineModels.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/EngineModels.ts#L84) · [L101-L102](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/EngineModels.ts#L101-L102)). The backend has a default and a computed property.
  - The overview's `contentSourceStatus`. The backend has a non-null default.
- **Dead branches:** `source.health ?? {}` ([`HomePanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/HomePanel.vue#L89-L90), [`ContentSourceHeader.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ContentSourceHeader.vue#L157-L158)), although the decoder already
  rejects an overview without `health` ([`CreateScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L304-L305)).
- **Fix:** the product stage is Prototype. Make all of these required, delete the feature flags and the dead branches, and run the
  demo with the full client.

### 08-9 (low) · apps/web: legacy route redirects
- **Where:** [`Routes.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/router/Routes.ts#L37-L38) · [L213](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/router/Routes.ts#L213) send `runs`, `posts`, `subscriptions` and `hosts` to Sources.
  `:127` sends `sources/:id/activity` to Runs. A test pins the activity redirect ([`Routes.test.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/tests/Routes.test.ts#L85)).
- **Fix:** these are shims for removed addresses. Delete them and the test.

### 08-10 (low) · fe-scfd admin, kit and contracts: dead surface
- **Unused session members:** `pull` ([`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L1212); it also runs a read through `mutate`, with a "Delivery cursor
  advanced." notice), `readContentSourcePosts` ([L1108](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L1108)), `savePipeline` ([L860](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L860)), `cancelRun` ([L906](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L906)) and `clearMessages` ([L376](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L376)).
  No panel calls them.
- **Unused kit and contract surface:**
  - `listContentSourcePosts` is reachable only through `readContentSourcePosts`.
  - `CatalogContentSourceSwitch` ([`CatalogContentSourceModel.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/CatalogContentSourceModel.ts#L59)) is unused; the kit inlines the body ([`CreateScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L690)).
  - `OperationResultStatus` and `ApiKeyModel` are unused.
  - `StateWords` ([`ContentSourceWords.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ContentSourceWords.ts#L448)) and `lastPostFollowUpCaptureText` are exported from `./admin` but used nowhere.
- **Fix:** delete them. Keep `ConsoleNotices`, which the README documents for hosts.

### 08-11 (low) · fe-scfd admin and contracts: scopes and states checked by string literal
- **Where:** `can(scope: string)` ([`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L292)) is called with `'pipelines:manage'`, `'sources:manage'`, `'tenants:manage'`
  and other literals at about twelve call sites ([`ContentSourceSettingsTab.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ContentSourceSettingsTab.vue#L71-L72), [`PipelineStageCard.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/PipelineStageCard.vue#L47-L48), `SubscribersPanel.vue`,
  `ConsoleNav.vue` and others). The ready literal `'ready'` appears at [`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L559) · [L598](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L598). `ScfdScopeConstants` is exported and
  never used.
- **Also:** `ContentSourceImagePreset` is a bare string union ([`ContentSourceImagePolicy.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/ContentSourceImagePolicy.ts#L2)). `AttentionRowKind` adds the literal
  `'workerOff'` ([`ContentSourceSummary.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ContentSourceSummary.ts#L12)).
- **Convention broken:** `conventions/development/frontend/core/lla/components/enums.md`. A closed set is typed as its enum and
  compared by member. Value sets are never bare unions.
- **Fix:** add a `ScfdScope` type from `ScfdScopeConstants` and make it `can(scope: ScfdScope)`, with members at the call sites.
  Make `ContentSourceImagePreset` a const object. Use `ReadState.Ready`.

### 08-12 (low) · contracts: mirror names diverge from the backend, and a UI-only member sits in a wire enum
- **The name pairs.** The values match, which was checked, but a grep from a backend type finds no FE twin:

  | FE mirror | Backend type |
  |---|---|
  | `CatalogContentSourceState` / `Kind` / `HostModel` / `SetUpModel` / `Switch` | `CatalogStatus` / `CatalogType` / `CatalogHost` / `CatalogContentSourceRef` / `CatalogSwitchRequest` |
  | `StageMode` | `ContentSourceStageModeType` |
  | `AttentionKind` | `ContentSourceAttentionType` |
  | `AttentionSeverity` | `ContentSourceAttentionSeverityLevel` |
  | `ContentSourceOverviewState` | `ContentSourceCollectionStatus` |
  | `ContentSourceSectionOverviewModel` | `ContentSourceSectionModel` |
  | `HostChallengeKind` | `ChallengeType` |
  | `LinkCheckOutcome` | `LinkSignalType` |
  | `LinkCheckRunKind` | `WorkType`, snake case |
  | `SubscriptionMode` | `DeliveryModeType` |
  | `ProcessedSubjectType` | `PostSubjectType` |
  | `ContentSourceReadingUpdate` | `SetReadingPaceRequest` |
- **UI-only member:** `AttentionKind.WorkerOff` ([`ContentSourceSummaryModel.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/ContentSourceSummaryModel.ts#L81)) is a console-only row in an enum that mirrors
  `ContentSourceAttentionType`, which has no such member.
- **Fix:** name each mirror after its backend type. Move `WorkerOff` into the admin row kind.

### 08-13 (low) · contracts and B Abstractions: the route mirror is a grab-bag of absolute and relative paths
- **Mixed origins:** [`RegistrationRouteConstants.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/RegistrationRouteConstants.ts#L1) says it mirrors the backend's
  `RegistrationRouteConstants`, which has 6 members, but it holds 15. They come from `ContentSourceRouteConstants`,
  `PostRouteConstants` and plain controller literals. `api/runs`, `api/hosts`, `api/subscriptions`, `api/settings/content-source-images`
  and `api/system/status` have no backend constant ([`RunsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L22) · [L135](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Runs/Controllers/RunsController.cs#L135), [`SubscriptionsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Delivery/Controllers/SubscriptionsController.cs#L18),
  [`ContentSourceImagePolicyController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/ContentSourceImagePolicyController.cs#L18), [`SystemController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Status/Controllers/SystemController.cs#L13)).
- **Two path styles:** `SubjectRouteConstants` is relative ([`SubjectModels.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/SubjectModels.ts#L204)) while the registry routes are absolute.
- **Hardcoded in the app:** [`SystemApi.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/integration/system/SystemApi.ts#L10) hardcodes the status route the contracts already hold,
  and [`UseScfdIdentity.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/application/identity/UseScfdIdentity.ts#L35) hardcodes `/api/console/access`.
- **Fix:** the backend owns one route-constant class per resource in `Abstractions`, and controllers use it. The FE mirrors each class
  one-to-one with one path style. The app reads its routes from contracts.

### 08-14 (low) · fe-scfd admin: the filter address reaches into `$router`
- **Where:** [`UseContentSourceFilterAddress.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/UseContentSourceFilterAddress.ts#L82) reads `appContext.config.globalProperties.$router` and casts it, with a
  `history.replaceState` fallback. That bypasses the package's own `ConsoleNavigation` seam.
- **Also:** the Sources gallery's equivalent binding lives in the app instead ([`ContentSourcesPage.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/presentation/console/pages/ContentSourcesPage.vue#L22-L62)).
  An embedding product re-implements it, which runs against "the console never builds a management screen of its own".
- **Fix:** add query read and replace to `ConsoleNavigation`. Move both bindings into fe-scfd on that seam, so every page is a
  one-line composition.

### 08-15 (low) · fe-scfd contracts and admin: subscriptions lose `type` and `name`
- **Where:** the mirror ([`EngineModels.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/EngineModels.ts#L214-L224)) drops `type`, `name`, `selector`, `rules` and others from `SubscriptionModel`
  (`B/packages/Abstractions/Delivery/SubscriptionModel.cs`).
- **Effect:** a selector subscription renders as an unnamed "A selection of posts" ([`SubscribersPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L84-L86)), and a webhook mode
  prints the raw value ([L189](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubscribersPanel.vue#L189)).
- **Fix:** mirror `type` and `name`. Label by type: a channel by source · section, tag and keyword by filter key, a selector by its
  name. Give every mode words.

### 08-16 (low) · contracts: a section `name` is required in the FE but nullable in the backend
- **Where:** [`ContentSourceOverviewModel.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/ContentSourceOverviewModel.ts#L77) declares `name: string`. The backend `ContentSourceSectionModel.Name` is `string?`,
  set from `pipeline.Name` ([`ModuleContentSourceOverviewBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/ModuleContentSourceOverviewBroker.cs#L181)), and nulls are omitted on the wire.
- **Fix:** make it `name?: string` and fall back to `sectionLabel`.

### 08-17 (low) · apps/web: the dev proxy has no `/hubs` entry
- **Where:** [`web/vite.config.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/vite.config.ts#L81-L87) proxies only `/api`. The run hub is `/hubs/scfd`.
- **Effect:** the v0.4 swap (08-6) will fail under `pnpm dev`, because negotiation hits Vite.
- **Fix:** add `'/hubs': { target, ws: true, secure: false }`, or mount the hub under `/api`.

### 08-18 (low) · kit: the client option wiring is copied three times
- **Where:** [`CreateRegistryClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateRegistryClient.ts#L61-L69), [`CreateScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L520-L529) and `CreateSubjectsClient.ts` (`createApiClient` block).
- **Also:** `'X-Api-Key'` is a literal at [`CreateScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L522) instead of `ApiKeyConstants.headerName`. `retry: false` repeats
  the SDK default.
- **Fix:** one internal `apiClientOf(options)` shared by all three.

### 08-19 (low) · fe-scfd admin and B Hosting: the subjects year filter runs on the client over the first 100 results
- **Where:** [`SubjectsPanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubjectsPanel.vue#L54) · [L70-L75](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/SubjectsPanel.vue#L70-L75). The backend search has no year parameter ([`SubjectsController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Subjects/Controllers/SubjectsController.cs#L32-L34)).
- **Effect:** a subject from the chosen year outside the first page is not found.
- **Fix:** add `year` to the search route, the broker query and `SubjectSearchQuery`, and drop the client-side filter.

### 08-20 (low) · apps/web: `placeLocation` works by coincidence, and harvest names remain
- **`placeLocation`:** its `default: return { name: place.kind }` ([`ConsolePlaces.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/application/navigation/ConsolePlaces.ts#L79-L80))
  works only because the `PlaceKind` and `RouteName` values for Home, Pipelines, Subjects and Access happen to be equal. Make the
  switch exhaustive with a `never` check.
- **Harvest names:**
  - [`UseScfdIdentity.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/application/identity/UseScfdIdentity.ts#L27) · [L82](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/application/identity/UseScfdIdentity.ts#L82) · [L87](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/application/identity/UseScfdIdentity.ts#L87) use `'harvest.identity'` and throw "Harvest Identity requires its app provider."
  - [`vite.config.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/vite.config.ts#L69) reads `HARVEST_SOURCE_REVISION`, which nothing sets; the Dockerfile passes `VCS_REF`.
  - Rename these to scfd and drop the dead variable.

## Doc drift

- **08-D1 · [`frontend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/frontend-guidelines.md#L9):** lists `./kit` as `createRegistryClient` only. The kit also exports
  `createScfdClient` and `createSubjectsClient`.
- **08-D2 · [`frontend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/frontend-guidelines.md#L36):** says a page's path is "a constant in `fe-scfd/contracts`". Paths are literals in `Routes.ts`,
  and contracts hold no page paths.
- **08-D3 · [`frontend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/frontend-guidelines.md#L689) and [`CreateDemoScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/integration/demo/CreateDemoScfdClient.ts#L336):** cite `ContentSourceCollectionSelection.DetailsKinds`. The
  backend member is `DetailsTypes` ([`ModuleContentSourceOverviewBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/ModuleContentSourceOverviewBroker.cs#L52)).
- **08-D4 · [`frontend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/frontend-guidelines.md#L694) and [`EngineModels.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/EngineModels.ts#L101):** cite `RunAttention.Matches` and
  `RunModel.NeedsAttention`. The backend has `RunAttention.IsMatch` ([`RunAttention.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Runs/RunAttention.cs#L11)) and
  `RunModel.IsAttentionNeeded`.
- **08-D5 · [`frontend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/frontend-guidelines.md#L10-L12):** the page list omits Available, Media (`settings/media`) and the pipeline and stage pages.
- **08-D6 · [`fe-scfd/README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/README.md#L15):** `ContentSourcePanel` tabs omit Pipelines. "forwards … to both SCFD clients" should
  say three clients.
- **08-D7 · [`web/package.json`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/package.json#L6):** says "The standalone SCFD console demo." It is the deployed console.
- **08-D8 · [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L637):** the polling-swap task omits the session interval
  ([`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L1225)) and the per-pipeline runs reads (08-6).
- **08-D9 · [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L51):** says "`VITE_API_TARGET` selects a local API key host". It sets the dev proxy's API target, and only from
  the shell environment (08-P1). [`composition.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/composition.md#L20) pairs it with `pnpm dev:http`, while the guidelines
  (`:785`) use `pnpm dev`.

## Missing tests

- **08-T1 · contract conformance (cross-tier):** nothing checks the mirror against the backend models. That gap let 08-7, 08-15 and
  08-16 through. Fix: the backend E2E tier writes golden JSON for each console read, as `B/tests/Contract` does for `wod.event.v1`, and
  fe-scfd unit tests decode it through the kit decoders and assert every declared field is present.
- **08-T2 · `createSubjectsClient` (fe-scfd unit):** no test covers its routes, query names (`q`, `type`, `domain`, `limit`, `year`,
  `role`, `cursor`, `from`, `to`) or decoders.
- **08-T3 · `registerTenant` against a slug-checking fetch double (fe-scfd unit), or an E2E register with a two-word name:** would
  catch 08-1.
- **08-T4 · tenants read failure and refresh (fe-scfd `ScfdConsole.test.ts`):** 08-3.
- **08-T5 · connect timeout with a never-resolving read (fe-scfd unit):** 08-4.
- **08-T6 · `UseContentSourceFilterAddress` (component):** untested on the router path: back and popstate read-back, removal of owned
  keys on leaving, router against history fallback. Only the bar's own two cases exist ([`ContentSourceFilterBar.test.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/tests/ContentSourceFilterBar.test.ts#L108) · [L123](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/tests/ContentSourceFilterBar.test.ts#L123)).
- **08-T7 · raw post trail (apps/web `Routes.test.ts`):** the post page's crumb and phone bar carry the title (08-2).
- **08-T8 · summary decoder (kit unit):** no case covers an unknown stage type or severity (08-P2); only "malformed body" exists
  ([`ContentSourceOverview.test.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/tests/ContentSourceOverview.test.ts#L385)).
- **08-T9 · apps/web architecture (lint test in `Architecture.test.ts`):** no rule enforces "pages compose only `fe-scfd/admin`".
  Pages may not import `@wod-sdk-beta/fe-scfd/kit`, call `useScfdConsole` or build data hooks; `presentation/console/pages/*` should
  import from `fe-scfd/admin` only.
- **08-T10 · `SystemApi` decoder and `UseSystemStatus` (apps/web unit):** no test. Also the sign-in `returnUrl` (08-5).

## False positives

- **Stage save drops `catalogUrl`:** correct. The backend refuses a non-null `CatalogUrl` ([`RegistrationRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationRules.cs#L105-L106))
  and strips it on read ([`RegistrationMapper.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationMapper.cs#L116)).
- **Stage save drops `isDisabled`:** harmless. The backend keeps `options.IsDisabled ?? previous.Stage?.IsDisabled`
  ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L546)).
- **`PipelineLimits` lacks `maxBytes`, `maxRequests`, `maxDuration` and `maxProbes`:** the FE type has an index signature
  ([`PipelineModel.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/contracts/PipelineModel.ts#L40)), and `PipelineUpdate.limits` sends only the supplied keys, so the rest keep their values.
- **Decoders test `=== undefined` and so would reject `null`:** the hosts emit no nulls. `AddControllersWithSdkJson` applies
  `JsonOptionsConstants.Default` with `WhenWritingNull`.
- **Enum drift:** every FE value set matches its backend enum under its converter. The default is camelCase; `ChallengeType`,
  `LinkSignalType`, `DeliveryEventType` and `ApiKeyScopeType` use PascalCase; `lastCheckRunType` uses snake case; `ProcessingPassType`
  and `ExtractionUseCaseType` use kebab case on their properties.
- **Content-source rename leftovers on the wire:** none. `sources:manage` is the backend scope value too
  ([`ScfdScopeConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/ScfdScopeConstants.cs#L10)).
- **The demo leaks into production:** `F/apps/web/dist`, built 2026-12-14 13:25, contains no demo string. The mode checks fold.
- **API key in `sessionStorage`:** only on localhost and only for a console that owns its connection ([`ConsoleSession.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/ConsoleSession.vue#L34-L41)). The
  package default keeps it in memory.
- **Retry differs between the registry client and the scfd client:** the SDK default is `retry = false`.
- **Unsafe external links:** every external `href` goes through `webUrlOf` or an `https://` check ([`PipelinePanel.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/PipelinePanel.vue#L214)).
- **`resetView` keeps the old subscriptions and catalog:** `disconnect()` clears them before every API-key connect
  ([`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L745-L777)), and Identity sessions remount the provider by its epoch key ([`ConsoleSession.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/ConsoleSession.vue#L87)).

## Checked, nothing found

- **Routes:** every kit call maps to a `Hosting` or `Scfd.Api` route with the same verb, path and query names. That covers tenants,
  sources and capabilities, overview, summary, posts and posts/query, processed and processed/query, revisions, the processing list,
  catalog and its PUT, reading, runs (list, by source, item, audit, cancel, start), pipelines (declare, update, pause, stages,
  discoveries), hosts, subscriptions (list, subscribe, events), the image policy and assets, system status and console access.
- **Request bodies:** these match `StartRunRequest`, `PausePipelineRequest`, `SetReadingPaceRequest`, `CatalogSwitchRequest`,
  `SubscriptionDeclaration`, `ScheduleDeclaration` and `ContentSourceImagePolicyUpdate`. The image policy's scope gate
  (`tenants:manage`) matches its controller.
- **Model shapes:** all other FE interfaces match their backend records field for field (script diff), including `ContentSourceModel`,
  overview, summary, runs page, processed details, subject models, `PostModel`, `PostLinkModel`, `TenantModel` and `ApiKeyModel`.
- **apps/web composition:** each of the 13 pages composes a single `fe-scfd/admin` panel. `AppLayout` and the shell (nav, trail,
  phone bar) build no management screen. The only exception is 08-14's address binding.
- **Demo:** the synthetic client runs through the real `createScfdClient` with a fetch transport, so the decoders run in the demo.
  Its images are inline SVG, and status and identity requests are off in demo mode.
- **Type safety:** there is no `any`. The one `as unknown as` ([`CreateScfdClient.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/kit/CreateScfdClient.ts#L673)) follows a shape check. The other casts
  follow a membership check ([`UseContentSourceFilterAddress.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/UseContentSourceFilterAddress.ts#L69), [`ContentSourcesGallery.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ContentSourcesGallery.vue#L259)).
- **Package check:** `check-package.mjs` enforces the three exports, the peer floor and the published file set.
- **Convention files read:**
  - `frontend-conventions.md`, `core/lla/components/enums.md` and `core/lla/notation/naming/naming.md`
  - `core/mla/domains/data/state-and-data.md` (§ Live data, § Long collections) and `auth.md` § Session expiry
  - The responsive references in the guidelines all resolve.
