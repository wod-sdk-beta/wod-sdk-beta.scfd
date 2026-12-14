# SCFD code-health analysis

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01).

> Every finding of the 2026-12-14 whole-repo review of SCFD, merged across 14 read-only reviews, re-checked at HEAD and
> ranked, with the decision queue for v0.4. Linked from [v0.4](../../planning/version-track/v0.4/v0.4.md) Iteration 22.

## Baseline

- The reviews read `1d54f2fd` on 2026-12-14; 04, 07 and 10 read `0401a774`, 1 test-only commit after `1d54f2fd`. The Core
  SDK pin is `11.0.45-beta`.
- Every cited line of each confirmed defect and medium plausible item was re-opened at HEAD `0401a774`; all are open.
- Line numbers in the area files refer to their base commit. `v0.4.md` lines moved since: `0401a774` added 1 line at [L16](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L16),
  and this batch's link added 2 after the Iteration 22 intro.
- Paths are relative to the repo root: `B/` = `engineering/codebase/scfd.backend-services/`, `F/` =
  `engineering/codebase/scfd.frontend-services/`, and a path that starts with `packages/`, `sources/`, `service/`,
  `delivery/`, `to-extract/`, `tests/` or `tools/` sits under `B/`.
- Another chat held uncommitted edits to `CLAUDE.md`, `engineering/development/source-catalog.md` and
  `engineering/development/sources-family.md` throughout; drift findings on those files judge the text as read.

## Scope and method

- 10 area reviews cover the whole repo: contract, engine, store, to-extract, sources, service, tests and CI, frontend,
  docs and architecture.
- 4 repository-layer reviews answer the developer's 8-point brief: (1) ECA Aggregates and Persistence gaps;
  (2) `EfContentRepository` and its 4 implementations; (3) immutable identities, mutable fields, navigations;
  (4) validators against entities and DB constraints; (5) rejected writes, rollback, retries, change tracking, related
  writes; (6) route transfers, migration 091, uniqueness, partial host registrations, history; (7) missing repository
  conformance and integration tests; (8) components that belong in Core.
- No review built, restored, ran or applied anything. A confirmed defect is traced in code with a reproduction; a
  plausible item names the run that settles it.
- Ids keep their review's form (`03-7`, `04-D2`). Repository-layer ids carry the review letter: `A-C1` is review A's C1,
  `C-C1` review C's `C-1`, `D-T3` review D's third top missing test, `D-D4` its design improvement 4.
- One issue found by several reviews is one entry that lists every id; the first id owns the entry.

## Health verdict

- **Counts:** 42 confirmed defects (2 high, 22 medium, 18 low), all open at `0401a774`; 34 plausible; 23 points.
- The engine core holds: claims, fences, leases, auto-off, the run feed and both pull cursors survive close reading
  (02), the fetch edge locks and meters every request (05), and the contract keeps one coherent 3-form shape (01).
- The edges break: the startup package sync turns store conflicts into boot crashes or unsynced serving, the challenge
  detector and the robots parser misread ordinary pages, and 2 CI paths report green over untested code.
- The structure is inverted: the 2,160-line ECA family carries 10 MSBuild guards and 16 architecture facts, while the
  28,144-line `Module` and the 311-type contract carry no layer rule (10).
- 2 source models run side by side; the one v0.4 has matured since 2026-12-09 has no production caller (10-9).
- The docs lag the Collection/ECA split, the 088 permission drop and the 090 rename; `CLAUDE.md` gives agents 2
  opposite pause rules (09-10).

## Top 10 risks

| Rank | Risk | Ids | Cost |
|---|---|---|---|
| 1 | 2 source models; the matured one has no caller while provisioners declare 15 of 17 sources at run time | 10-9 · 05-9 · 05-10 · C-C1 · 04-D1 | v0.4 hardens code production does not run, and every boot retires the provisioners' rows |
| 2 | The startup package sync fails the boot or serves an unsynced store | 04-1 · A-C2 · B-C2 · C-C2 · 06-8 · 04-3 · 04-P1 · 06-2 | a held address, a case-variant name or a route collision stops `Scfd.Api`; a Files error leaves sources unsynced behind one log line |
| 3 | The fetch posture misreads ordinary pages | 05-1 · 05-2 · 05-3 · 05-13 | a Cloudflare JSD snippet pauses a whole host and feeds pipeline auto-off; `*`-led disallows and long crawl delays go unhonoured |
| 4 | CI reports green over untested code | 07-1 · 07-2 · 07-16 | a test tier runs in no gate, the image conformance run executes 10 of 57 cases, and no rule guards the SCFD package layers |
| 5 | The migration gate and the server floor are unchecked | 03-2 · 09-2 · 03-1 · 03-3 | an older image boots on a contracted schema and fails at its first read; PostgreSQL 16 fails at 090 while 3 docs promise 16+ |
| 6 | The engine loops and loses work | 02-1 · 02-2 · 06-3 | captures after a refused one are lost every run; a throwing AI row is re-claimed every 2 minutes forever; event-match spend escapes the budget |
| 7 | The contract is not the boundary and the forms diverge | 10-3 · 10-1 · 10-2 · 10-13 · 01-16 | `Hosting` names 64 `Module`-internal types; search and media exist in one form only; a tenant key can disable shared pipelines |
| 8 | Repository writes are unsafe without the advisory locks | B-C1 · A-C1 · A-C3 · B-P3 · D-T3 | a stale candidate reverts a concurrent writer's fields, and EF models the pipeline FK against the wrong principal |
| 9 | Unbounded work runs under global locks, with no retention | 02-9 · 02-3 · 02-11 · 02-7 · 03-D10 | every capture write waits behind backfills; console reads and claims grow with the whole history |
| 10 | Docs and lists are kept by hand | 09-10 · 09-D2 · 01-9 · 06-24 · 09-D3 | agents read opposite pause rules, operators run documented commands that exit 1, and 7 package inventories drift apart |

## Conflicts

- Resolved: A-D9 calls the broker's declare path test-only, but both provisioners declare through it in production
  ([`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L55), [`MarketplaceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L244)).
  B-P3 and C-C1 stand, and B-P3 rises to medium.
- Resolved: A-P2 stays plausible. 03-FP1 shows EF's table-name tie-break orders the inserts today; only A-C1's fix makes
  the order modeled.
- Resolved: 07-1, 04-2 and 09-1 each propose a tier selector. The merged fix derives the tiers from
  `B/Scfd.BackendServices.slnx` in `B/tools/run-backend-tests.py`; 10-15 moves the derivation to the shared workflow.
- Open: 06-11 against 10-2 and 10-6 (#6), 05's fixes in Collection against 10-5's move to ORE (#5), 01-M1, 07-18 and
  01-17 against 10-13's single consumer contract (#7), and 03's per-file migration tests against 03-D1's squash (#12).

## Confirmed defects

| Ids | Sev | Layer | Where | Defect | HEAD |
|---|---|---|---|---|---|
| 07-1 · 04-2 · 09-1 · 10-M7 | high | `.github/workflows` | [`publish-docker-image.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-docker-image.yml#L48) | `Eca.Registration.Tests.Unit` (17 sync planner tests) runs in no gate | open |
| 05-1 | high | `sources/Collection` | [`GenericChallengeDetector.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/GenericChallengeDetector.cs#L27) · [L50-L51](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/GenericChallengeDetector.cs#L50-L51) | a marker phrase anywhere in a 2xx page reads as a challenge or login wall and pauses the host | open |
| 04-1 | medium | `Eca.Registration` | [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L35-L43) | a declared source whose address another key holds raises 23505 and `Scfd.Api` does not start | open |
| A-C2 | medium | `Eca.Persistence` | [`ContentPublisherValidator.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentPublishers/Validators/ContentPublisherValidator.cs#L23-L25) | the store's case-insensitive name unique is unknown to ECA; a case variant escapes the sync as `DbUpdateException` | open |
| C-C1 | medium | `Eca.Registration` | [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L63) | the startup sync retires every provisioner-declared publisher and source, and nothing restores them | open |
| C-C2 | medium | `packages/Module` | [`ScfdModuleServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdModuleServiceCollectionExtensions.cs#L62-L63) | `AddScfd` reuses any registered `IDataSession`; the sync can run outside its transaction (latent) | open |
| B-C1 · D-T3 · D-D4 | medium | `Eca.Persistence` | [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L113-L138) | detached updates carry no original concurrency value; a stale candidate reverts a concurrent change | open |
| A-C1 · B-D8 · 03-FP9 | medium | `packages/Module/Persistence` | [`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L91) | EF maps `pipelines.content_source_id` to the settings row's own id; the store FK targets `content_sources(id)` | open |
| 02-1 | medium | `packages/Module/Engine` | [`WorkCompletion.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/WorkCompletion.cs#L75-L81) | a store refusal mid-page leaves earlier captures committed but uncounted and drops the rest of the page every run | open |
| 02-2 | medium | `packages/Module/Tagging`, `packages/Module/PostExtraction` | [`PostTagsBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Tagging/PostTagsBroker.cs#L143-L146) | a throwing queue row is re-claimed every lease forever, with no backoff, cap or recorded error | open |
| 01-2 | medium | `packages/Module/Delivery` | [`ModuleDeliveryBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/ModuleDeliveryBroker.cs#L338) | a subscription's `schema` is free text; a typo silently delivers `wod.post.v1` | open |
| 03-1 | medium | `packages/Module/Migrations` | [`042-drop-containers/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql#L175) | `ix_subject_relations_offer` indexes a JSON key renamed by 052 and 090; the listing lookup scans | open |
| 03-2 | medium | `packages/Module/Migrations` | `B/packages/Module/Migrations/` | 0 of 48 contract files carry `-- @contract`; an older image passes the boot level check | open |
| 09-2 · 03-D8 | medium | `packages/Module/Migrations` | [`090-content-source-rename/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L51) | `uuidv7()` needs PostgreSQL 18, while 3 docs promise 16+ and the self-test checks no version | open |
| 10-1 | medium | `packages/Abstractions`, `packages/Module` | [`IRealEstateSearchBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Reads/IRealEstateSearchBroker.cs#L7) | listing search exists in the Client form only; `AddScfd()` leaves it unregistered | open |
| 10-2 | medium | `packages/Module`, `service/` | [`DeliveryMediaFiles.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Delivery/DeliveryMediaFiles.cs#L36-L41) | the engine reads `source_assets`, written only by the unpacked host; Form 1 never fills `fileRef` | open |
| 01-1 | medium | `packages/Client` | [`ApiRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Registration/ApiRegistrationBroker.cs#L110-L117) | a client timeout escapes as `TaskCanceledException` instead of `ExternalUnavailable` | open |
| 05-2 | medium | `sources/Collection` | [`RobotsRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/RobotsRules.cs#L62) | robots rules that start with `*` are dropped; disallowed paths are fetched | open |
| 05-3 | medium | `sources/Collection` | [`RobotsRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/RobotsRules.cs#L69) | a `Crawl-delay` above 30 s is cut to 30 s silently | open |
| 06-1 | medium | `service/Scfd.Api` | [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L19-L20) | the OpenAI models are read before the target and local settings files load | open |
| 06-3 | medium | `service/Scfd.Infrastructure` | [`HaikuEventMatchAdvisor.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Subjects/Services/HaikuEventMatchAdvisor.cs#L56) | event-match model calls bypass the spend guard and the inference log | open |
| 06-2 | medium | `engineering/deployment` | [`compose.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/local-lanes/compose.yml#L30-L45) | the lanes map no Files service; every `scfd` container loops at boot | open |
| 07-2 | medium | `.github/workflows`, `tests/Scfd.Tests.Conformance` | [`conformance.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/conformance.yml#L90-L102) | the image conformance run executes 10 of 57 selected cases and reports green | open |
| 08-1 | medium | `F/packages/fe-scfd` admin | [`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L822) | "Register subscriber" sends the display name as the slug; a name with a space fails | open |
| C-C3 | low | `Eca.Registration` | [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L31-L35) | the category sync rewrites the categories of a conflicting or retired source | open |
| A-C3 · B-D2 | low | `packages/Module/Sources` | [`ContentSourceSettingsValidator.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Validators/ContentSourceSettingsValidator.cs#L26-L30) | the settings validator passes non-JSON policies, long catalog keys and unseeded retention classes the table rejects | open |
| B-C2 · B-P1 · C-P1 · C-D1 | low | `Eca.Aggregates`, `Eca.Persistence` | [`IContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentSourceCategories/Repositories/IContentSourceCategoryRepository.cs#L20) | since 091 `UpdateRangeAsync` returns Ok for a duplicate route that fails at commit as a raw `PostgresException` | open |
| 04-3 | low | `service/Scfd.Api` verbs | [`OcharoSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs#L36) | the `status` verbs write through the sync, and every verb ignores a failed sync | open |
| 04-4 | low | `Eca.Registration`, `sources/Module` | [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L287) | the sync and the provisioners leave registered sources under retired publishers | open |
| 04-5 | low | `Eca.Testing` | [`ContentPackageChecks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Testing/ContentPackages/ContentPackageChecks.cs#L112-L120) | `Valid` passes 2 bindings on one source key that the host refuses at boot | open |
| 04-6 | low | `Eca.Testing` | [`LogoChecks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Testing/Logos/LogoChecks.cs#L37-L40) | `LogoChecks` passes `javascript:` links, `set`, `animate` and `foreignObject` in public logos | open |
| 01-3 | low | `packages/Client` | [`ScfdDataHttp.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/Delivery/ScfdDataHttp.cs#L37-L51) | the HTTP form drops the `messageKey` metadata the other forms return | open |
| 01-4 | low | `packages/Abstractions` | [`ContentSourceRegistration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceRegistration.cs#L19-L30) | the `IsAiAllowed` alias lets the last writer win, against `contract.md` | open |
| 03-3 | low | `packages/Module/Migrations` | [`081-post-source-shape/Rollback.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/081-post-source-shape/Rollback.sql#L10-L18) | 081's rollback cannot rerun and restores an enum label 054 never had | open |
| 05-4 | low | `sources/Module/Ocharo` | [`OcharoFashionFilter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoFashionFilter.cs#L40) · [L47](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoFashionFilter.cs#L47) | `ocharo-fashion-v1` passes Silk Road tourism events | open |
| 05-5 | low | `sources/Module/Ocharo` | [`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L153) | setup's `modelProcessing` never reaches the synced `afisha_website` (latent) | open |
| 06-4 | low | `service/Scfd.Persistence` | [`PostgresContentSourceAssetRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L51-L57) | the per-post image limit counts media positions, not images | open |
| 06-5 | low | `tools` | [`verify-olx-live.py`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L75) | the live OLX check reads `family`, `handle`, `robotsPolicy` and `ai`, removed on 2026-12-09 | open; reads at [L75](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L75) · [L80](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L80) · [L87-L91](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L87-L91) |
| 08-2 | low | `F/apps/web`, `fe-scfd` admin | [`AppLayout.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/AppLayout.vue#L137) | a raw post's trail and phone bar say "Post", never its title | open |
| 08-3 | low | `fe-scfd` admin | [`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L656) | a failed tenants read shows "No subscribers yet" and never refreshes | open |
| 08-4 | low | `fe-scfd` admin | [`ScfdConsole.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/src/admin/scfdConsole/ScfdConsole.ts#L638-L641) | connecting has no read timeout | open |
| 08-5 | low | `F/apps/web` | [`ConsoleSession.vue`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/src/bootstrap/ConsoleSession.vue#L45) | the sign-in return URL is always `/` | open |

## Plausible

| Ids | Sev | What | Run that settles it |
|---|---|---|---|
| 02-3 | medium | the source overview scans every run, link and capture per request | `EXPLAIN (ANALYZE, BUFFERS)` of `PostCountsAsync` and `LastRunsAsync` on a production-size copy |
| 04-P1 | medium | a store holds `www.olx.uz` or `www.afisha.uz` under a key 089 did not map; 04-1 fires at boot | the `content_sources` query in 04-P1 on haven, ocharo and prod |
| 05-6 | medium | readers take an offset-less timestamp as host time, UTC or Tashkent | each reader fixture with the offset stripped under `TZ=UTC` and `TZ=Asia/Tashkent` |
| 06-6 | medium | the default compose Files URL resolves to nothing; the host crashes or serves unsynced | `docker compose up` with `.env.example` and no Files container |
| 07-7 | medium | `core-latest` runs 21 test projects in one 30-minute job with no hang timeout | dispatch `core-latest` and compare with the 5 delivery backend jobs |
| 09-P1 · 04-D2 · 10-7 | medium | no packable package passes the release check; `README.md` install lines fail | `bash engineering/scripts/pack-smoke.sh` |
| 10-P1 · 01-22 | medium | 3 snake-case algorithms write the store, the wire and the verbs | a unit test comparing the 3 mappers over every SCFD enum plus acronym and digit samples |
| A-P1 | medium | legacy `urn:` and pre-`f489ffe0` URLs fail the update validator; those rows can never change | A-P1's URL query on production, `UpdateAsync` on one row |
| B-P3 · A-D9 | medium | the provisioners' declare path writes source rows past `ContentSourceValidator` and the identity guard | `DeclareContentSourceAsync` with Instagram and `ReadMethod = Page` |
| 01-P1 | low | `[FromQuery] CancellationToken` puts `ct` in the OpenAPI document | read `/openapi/v1.json` on a local `Scfd.Api` |
| 01-P2 | low | each request resolves its caller 3 times, with a key read each | command logging over one `GET /api/runs/{id}` |
| 02-4 | low | 2 worker processes can each run an item of one lane | 2 hand-interleaved claim connections |
| 02-5 | low | a fetch-host advisory lock can leak onto a pooled connection | a failure injected after the lock, an acquire from a second connection |
| 02-6 | low | a check on a path-restricted pipeline starves behind out-of-scope links | a restricted pipeline with more out-of-scope due links than `MaxProbes` |
| 02-7 · 03-P2 | low | the claim sorts every due item, detoasts `runs.frozen` and misses its index; `work_item` is never pruned | `EXPLAIN ANALYZE` of the claim over ~50k queued and 10^5 done items |
| 02-8 | low | text search snapshots every match | time an empty-text browse and count the snapshot rows |
| 03-P1 | low | `pg_trgm` is called unqualified | migrate into a database with `pg_trgm` in schema `ext` and no `public` on the role's `search_path` |
| 04-P2 | low | a broken external enum surfaces as `TargetInvocationException` | boot a test host that binds `[EnumRoute(null!)]` |
| 05-7 | low | the `public` audience syncs OLX and Afisha with no reader | boot with `Scfd:Sources:Audience=public` and start a run on `olx_uz_website` |
| 06-7 | low | the image queue scan and claim grow with every post since the cutoff | `EXPLAIN (ANALYZE, BUFFERS)` of both statements on the Haven snapshot |
| 07-3 | low | `PostSearchEndpointTests` replays 345,600 timer ticks | time the test as is and with one-minute advances |
| 07-4 | low | the pacing unit tests race the wall clock | 200 runs of `Scfd.Collection.Tests.Unit` under CPU stress |
| 07-5 | low | `TwoCaptchaSolverTests` waits by counting 1,000 yields | 200 runs of `ScfdAdapters.Tests.Unit` under CPU load |
| 07-6 | low | `ScfdEngineTests` gives the snapshot horizon 2 s | the Integration tier 20 times on a 2-core runner |
| 08-P1 | low | `VITE_API_TARGET` and `VITE_HTTPS` are read from the shell only | set them in `apps/web/.env.local` and run `pnpm dev` |
| 08-P2 | low | one unknown stage or severity blanks the whole Overview | an integration case with a legacy `capture` schedule |
| 10-P2 | low | the contract's static Tashkent zone throws without tz data | `ContentSourcePostDates.Timing` in Alpine without `tzdata` |
| A-P2 | low | a new source and its pipelines insert in table-name order, not modeled order | SQL logging while declaring a source with passive sections |
| A-P3 | low | normalized URLs meet a raw-text unique address | compare every `content_sources.url` with `new Uri(url).AbsoluteUri` |
| A-P4 · B-D6 | low | a host without `AuditInterceptor` writes default timestamps | a test host without the interceptor |
| B-P2 | low | `IDataSession` logs a known rollback as an uncertain commit | a colliding `UpdateRangeAsync` inside a unit, `CompleteAsync` |
| B-P4 | low | tracked rows left by the broker make later ECA writes in the scope throw | redeclare, `sources.UpdateAsync` in one scope |
| B-P5 | low | a retrying strategy double-inserts after an ambiguous commit in non-SCFD hosts | cut the connection after COMMIT during `CreateAsync` |
| C-P2 | low | `ApplyEcaConfigurations()` by default maps an abstract root; categories read empty | a context with no closed type and rows present |

## Design themes

- **Source model:** collection runs on adapter sections, pipeline scopes and provisioners, while the matured model
  (ECA categories, collection brokers, Collection pipelines) waits unwired; OLX alone has 2 integrations (10-9, 05-9,
  05-10, 04-D12, 05-11 · 03-D9).
- **Boundaries and forms:** `Hosting` sends `Module`-internal messages, the contract mixes 4 packages' worth of surface,
  routes and bodies are literals on both sides, and 10,000 lines keep 3 forms in step for no named consumer (10-3,
  01-18 · 10-6, 01-19 · 08-13 · 10-14, 10-13, 07-16 · 10-M1).
- **Store:** SCFD owns ECA's DDL and enum mapping, entities skip the entity and EF conventions, jsonb columns use wire
  options, and 91 migration files carry orphans and history (A-D2, 03-D3, 03-D4, 03-D5, 03-D1, 03-D2).
- **Write safety:** store-only constraints surface as exceptions, not results, EF and Dapper write one settings
  aggregate, and updates loop one row at a time (A-D8, B-D1, D-D3, A-D10, B-D3, B-D4).
- **Engine load:** backfills and re-judges hold the global `posts` lock, enqueueing runs row by row under the scheduler
  lock, and append-only tables never shrink (02-9, 02-11, 03-D10).
- **Failure policy:** boot steps disagree on throw versus log, one Files error skips the whole sync, a refusal parks a
  discovery, and the AI lanes fence their settles differently (06-8, 04-D7, 02-14, 02-13).
- **Configuration and ops:** no settings root lets dead keys pass `config check`, a mediator switch hides in a
  sub-registration, and compose files still run Instagram and unregistered readers (06-9, 06-10, 06-23, 06-24).
- **Tests and CI:** tiers are hand-listed, 32 fixtures migrate from scratch beside a template, 2 E2E tiers boot one
  host, and nothing ties the TypeScript mirror to the C# models (07-1, 07-8, 07-9, 08-T1 · 10-M4).
- **Frontend:** the console polls every 5 s with one runs read per pipeline, and the mirror declares fields and
  compatibility branches the backend never needs (08-6, 08-7, 08-8, 08-12).
- **Vocabulary and docs:** one concept carries up to 5 names, every rename sweep left residue, and 7 docs keep the
  package inventory (10-16, 10-17, 02-18 · 09-16, 09-15, 09-D3).

## Target shape and walk order

From 10; each layer is confirmed, guarded and released before the next starts, and its guard lands with it.

| Order | Layer | Final shape |
|---|---|---|
| 0 | Vocabulary | the glossary names each concept once (#16); no code |
| 1 | Core kernel | staged enum, key and test-kit pieces in `WoD.Sdk.Beta.Be.Abstractions` and `.Testing`; one case mapper and the strict enum converters; framework-free Data and validation packages; review D's repository base (#9, #10) |
| 2 | World contracts | 1 target, 2 families: OMD (organization, brand, typed keys, registry contract, own test kit) and Platforms (platform records including websites, read methods, network constants) |
| 3 | ECA | `Eca.Abstractions` (`IContentPublisher`, `IContentSource`, specs, declarations, registry contract), `Eca.Aggregates` (entities, repositories, validators), `Eca.Persistence` (mapping, closed category mapping, own schema contract), `Eca.Registration`, `Eca.Testing` with the repository conformance |
| 4 | Fetch | ORE and Browser pinned; no fetching code in SCFD (#5) |
| 5 | Source packages | `Scfd.Sources.{Registry}`: content package, categories, reader, collection broker, media and dedup rules; OLX first, Afisha second |
| 6 | Engine families | `Registry`, `Collection`, `Posts`, `Delivery`, `Processing`, `Subjects`, `Search` and `Media`, each with its contract slice, repositories and a squashed baseline; vertical packs and a market profile as inputs |
| 7 | Contracts | the consumer contract (`Scfd.Delivery.Abstractions`), the source author's contract (`Scfd.Collection.Abstractions` with the step seams), the operator API owned by the host |
| 8 | Forms | `Scfd.Client` over the consumer contract; `Hosting` holds the application layer; conformance on `Module` and `Client` |
| 9 | Hosts | `Scfd.Api` composes and adds verbs; product presets leave (v0.4 Iteration 15) |
| 10 | Frontend | `fe-scfd` contracts checked against wire snapshots |
| 11 | CI and docs | tiers derived from the solution; `package-registry.md` generated from the graph |

Layers 1 to 3 unfreeze the release line. Layers 5 and 6 are walked as one OLX vector (category, section, pipeline scope,
collection step) before any other source. The walk settles 10-9.

## Points

The decision queue; each point needs the developer, and the first open one comes next.

- [ ] #1 **Source model** (10-9 · 05-9 · 05-10 · 04-D12): (a) one model: a pipeline's scope is a set of category
  members, a section derives from a category, Post Preview Capture calls the source's collection broker, and every
  source ships a content package; (b) keep adapter sections and delete the unwired collection brokers, Collection
  pipelines and category reads. Recommended (a), walked as the OLX vector.
- [ ] #2 **Declaration and retirement** (C-C1 · 04-D1 · 04-4 · A-D7 · C-D4): (a) provisioners resolve packaged sources
  by key and never declare, the scheduler and catalog read registration (a retired source runs nothing), and one
  database holds one package set; (b) record each row's declaration origin and retire package rows only; (c) key
  registration per host. Recommended (a), the open v0.4 item.
- [ ] #3 **Challenge posture** (09-D2): (A) never submit or route around a challenge; (B) resolvers: browser renderer,
  CAPTCHA solver, egress switch, account sessions (backlog Iteration 53); (C) remove the solver and IP pools (backlog
  S34, SOURCES-16). Record the pick once in `product/context.md` and delete the losing rows.
- [ ] #4 **Pause target and source state** (09-10 · 09-D1 · 05-16 · 10-19 · 10-DD3), after #3: (a) the rules follow
  the code: a challenge pauses the host lane, failures turn a pipeline's schedules off, and a source is catalog on/off
  plus `Retired`, dropping `ContentSourceStatus.Paused` and `IsPaused`; (b) move pause and auto-off onto the source.
- [ ] #5 **Where the fetch defects are fixed** (05-1 · 05-2 · 05-3 · 10-5): (a) fix in `B/sources/Collection` now;
  (b) pin ORE, delete `Collection/Fetching`, `Collection/Rendering`, `Integrations` and their contract folders, and fix
  in ORE where the defects reproduce. 05-1 pauses live hosts today; the pick turns on when ORE can be pinned.
- [ ] #6 **Service layers** (06-11 against 10-2 · 10-6): (a) keep the 4 Clean host projects and move the report SQL into
  `Scfd.Application` and `Scfd.Persistence`; (b) media copy becomes a `Module` lane behind a file-store port, report reads
  become Module read repositories behind operator brokers, and `service/Scfd.{Domain,Application,Infrastructure,Persistence}`
  go. Recommended (b): 10-2's fix empties those projects.
- [ ] #7 **Forms** (10-13 · 10-1 · 10-14 · 01-M1 · 07-18 · 01-17): (a) keep 3 forms for the whole contract and add
  `Module` search, operator-broker conformance and `Client` resilience; (b) one consumer contract and one `Client` that
  Events and Haven adopt, the operator API owned by the host and mirrored by `fe-scfd` only, fakes for the consumer
  contract only. Recommended (b), per capability-forms; it decides whether 01-M1 and 07-18 are built.
- [ ] #8 **Extraction targets** (10-7 · 04-D2 · 04-D11 · 07-22): (a) 7 targets as staged; (b) 3: `be` into core now,
  one world target with OMD and Platforms families, and ECA; delete `Posts.Abstractions`, `Ore.Urls`, the 8 network
  projects and the empty aggregator. Publishing stays paused until the kernel, world and ECA layers ship.
- [ ] #9 **Core moves from review D** (D's Core table · A-D1 · A-D3 · A-D6 · 04-D8 · 05-15): accept or keep per row:
  `EfContentRepository<TEntity>` generic parts with a `TId` and the concurrency token, `MustBeStringKey<TKey>`,
  `MustBeWebAddress(maxLength)`, the split `RepositoryConformance`, `HasStringKeyConversion<TKey>()`, the `Uri`
  conversion, and framework-free Data and validation packages. Options: stage now under `B/to-extract/be/`, or move with
  the ECA extraction.
- [ ] #10 **Core moves from review 10** (10-15 · 10-P1 · 06-21 · 07-21): the strict enum converters, one case mapper,
  `CursorPage<T>`, `ToAppResult`, one HTTP result reader, the stored JSON preset, `SqlExtensions`, `PostgresServer`,
  the image-run skip framework, the 2 analyzers and tier derivation. Options: move now, or as each layer is walked.
- [ ] #11 **Wire enum casing** (01-22): (a) camelCase every value and regenerate the goldens under a `refactor!` line,
  breaking the pages Events and Haven pin; (b) keep the mixed casings.
- [ ] #12 **Migration history** (03-D1 · 03-D2 · 03-2 · 03-3): (a) squash into one `001-baseline` equal to today's
  schema minus the orphans, adopted through the `baseline` verb or a set reset, retiring the rename tests; (b) keep 91
  files and add the fingerprint and rerun tests (03-MT1, 03-MT2, C-MT1, C-MT2). Recommended (a).
- [ ] #13 **PostgreSQL floor** (09-2 · 03-D8 · 09-M2): (a) 18: the self-test refuses older servers, 3 docs say 18+, and
  `uuidv7()` replaces `scfd.new_uuid_v7()`; (b) 16: edit the applied 090 and test the set on 16. Recommended (a): every
  tier and compose file runs 18.
- [ ] #14 **Tenant pipeline control** (01-16 · 01-9): (a) pipeline create, update, stage save, pause, start and cancel
  become operator-only and `PipelinesManage` and `PipelinesRun` leave the tenant scopes; (b) keep tenant scopes.
  Recommended (a), matching v0.4's "operators only enable or disable".
- [ ] #15 **Channel delivery rule** (02-10 · 02-23): (a) a channel takes every write on its source inside its scope;
  (b) it takes only its pipeline's runs. Either way a never-held post enters as `post.new`.
- [ ] #16 **Vocabulary** (10-16 · 10-17 · 09-18 · 10-8 · 07-9): adopt or rename: category (declared node), pipeline
  (collected scope, a set of categories), subscriber (`Tenant` retires), source package and reader;
  `IRegistrationBroker` splits into access, source registry and pipeline brokers; readers become
  `Scfd.Sources.{Registry}` with `Scfd.Sources.Tests.{Tier}`.
- [ ] #17 **Publisher identity** (10-18 · 04-D11): (a) the publisher is the brand, keyed by a typed `BrandKey` that
  carries `OrganizationKey`; (b) keep the organization key, one publisher per organization.
- [ ] #18 **Publisher name uniqueness** (A-C2): (a) ECA owns the case-insensitive rule: a `NameTaken` conflict in the
  plan, 23505 mapped to `ValidationError`, documented; (b) drop the SCFD-only `ux_content_publishers_name`.
- [ ] #19 **Category history** (C-D3 · C-D5 · A-D12 · C-D2): (a) routes unique among live members only, keeping a
  retired member's last route; (b) unique across all members, overwriting history. Record one enum per source
  key as a limit or key closed types by `(enum, source)`, and freeze key-to-enum bindings with a snapshot.
- [ ] #20 **`Scfd.RealEstate.Api`** (06-13 · 06-12): (a) fold its routes into `Scfd.Api` and delete the project and its
  Hosting-only code; (b) deploy it with a slot and a Files-free boot. Backlog "Retire legacy paths".
- [ ] #21 **Legacy processing and tools** (06-1 · 06-5 · 06-21): (a) retire `rental-terms@1` with `AddProcessingModels`
  and `Scfd:Processing:OpenAi`, and delete `verify-olx-live.py` and `ListingReplay`; (b) keep and repair them.
- [ ] #22 **Mirror fields with no backend** (08-7): (a) remove the 4 fields and their UI now; (b) build "Stated
  apartment availability" on both sides in one change.
- [ ] #23 **Walk order**: adopt the target shape's 12-layer order for v0.4 from Iteration 22 on, or keep the current
  iteration order.

## Index

| File | Covers | Confirmed | Plausible | Design | Doc drift | Missing tests | False positives |
|---|---|---|---|---|---|---|---|
| [01 contract](01-contract.md) | Abstractions, Domain, Client, Hosting, wire | 4 | 2 | 10 | 7 | 6 | 9 |
| [02 engine](02-engine.md) | Module lanes, Testing fakes and suites | 2 | 6 | 9 | 6 | 9 | 8 |
| [03 store](03-store.md) | Persistence, migrations 001-091, test databases | 3 | 2 | 11 | 3 | 7 | 9 |
| [04 to-extract](04-to-extract.md) | ECA registration and kits, OMD, ORE, social media | 6 | 2 | 12 | 11 | 10 | 10 |
| [05 sources](05-sources.md) | Collection, readers, integrations, `sources/Module` | 5 | 2 | 8 | 5 | 8 | 12 |
| [06 service](06-service.md) | `Scfd.Api`, service layers, tools, deployment | 5 | 2 | 15 | 7 | 9 | 11 |
| [07 tests and CI](07-tests-ci.md) | test tiers and workflows | 2 | 5 | 8 | 7 | 7 | 9 |
| [08 frontend](08-frontend.md) | console app, `fe-scfd` | 5 | 2 | 15 | 9 | 10 | 11 |
| [09 docs](09-docs.md) | repo docs | 2 | 1 | 5 | 19 | 2 | 7 |
| [10 architecture](10-architecture.md) | package graph, forms, Core, domain model, target shape | 2 | 2 | 17 | 10 | 8 | 12 |
| [A aggregates](repository-layer-a-aggregates.md) | brief items 1, 3 and 4 | 3 | 4 | 12 | 0 | 10 | 10 |
| [B write safety](repository-layer-b-write-safety.md) | brief items 2 and 5 | 2 | 5 | 8 | 0 | 12 | 11 |
| [C routes](repository-layer-c-routes.md) | brief item 6 | 3 | 2 | 5 | 1 | 11 | 11 |
| [D tests and Core](repository-layer-d-tests-core.md) | brief items 7 and 8; 8 Core candidates | 0 | 0 | 5 | 0 | 3 top gaps, 14 member rows | 8 |
| Total | 14 reviews | 44, merged to 42 | 37, merged to 34 | | | | |
