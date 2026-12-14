# 06 service -- Scfd.Api, the service layers, Scfd.RealEstate.Api, tools, deployment

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01); Core links to [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

Core = `wod-sdk-beta.be` at `v11.0.45-beta` (`Core:` prefix). Another chat had uncommitted edits to `CLAUDE.md`,
`source-catalog.md` and `sources-family.md`. Nothing was built, run or edited. Cited: repository-layer review C
(`C-*`) and the area files `03-*`, `04-*` and `05-*`.

## Summary

- Health: composition and startup order are sound. Migrate, then the AI set, the package sync, the catalog, the sections and the stage seeds all run before any worker starts. The media worker and image queue hold up under concurrency (SKIP LOCKED claim, idempotent uploads), and the verbs are well tested.
- Weak side: configuration and the ops files. They lag the 2026-12-09 cut to "Afisha and OLX only", and the 2026-12-14 boot-time Files requirement.
- Top risks: the local lanes cannot boot (06-2). Event-match AI spend escapes the spend guard (06-3). OpenAI settings are read before the target and local settings files load (06-1). The serving boot ignores a failed package sync (06-8). There is no settings root, so dead or misspelt `Scfd:*` keys pass `config check` (06-9).
- Doc drift: `deployment.md`, `instagram.md`, `local-lanes.md`, `deploy.yml` and both compose files still run Instagram, ANONS/CAEx/Uzexpocentre, Joymee/BirBir/Domtut and the old verb JSON. Several documented commands now exit 1 or do nothing (06-23, 06-24).
- Tools: `verify-olx-live.py` is broken (06-5) and ListingReplay is a finished one-off. `run-backend-tests.py` and both analyzers are correct. Scfd.RealEstate.Api is undeployed and needs Files to boot (06-12, 06-13).

## Confirmed defects

### 06-1 (medium) The OpenAI processing models are read before the SDK loads the target and local settings files
- Status: open at HEAD `0401a774`.
- layer: `service/Scfd.Api`
- where: [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L19-L20) calls `AddProcessingModels()` first, then
  `Hosting.Configure` → `AddApiDefaults` → `AddSettingsFiles`. [`PipelineStageConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/PipelineStageConfiguration.cs#L16-L22)
  reads `Scfd:Processing:OpenAi:ApiKey` and `Models` at that moment. Core `src/Foundation/Configuration/SettingsFileExtensions.cs`
  (remarks and `AddSettingsFiles` summary): `AddApiDefaults` inserts `appsettings.Target.json` and `appsettings.Local.json`,
  "so call it first only when the host reads settings before that".
- what: only `appsettings.json`, environment variables and the command line are visible. A Wheelhouse target renders its
  settings into `appsettings.Target.json` (deploy-descriptor.md § Settings at deploy), and an IDE run reads `appsettings.Local.json`.
- reproduction: put `Scfd:Processing:OpenAi:ApiKey` and `Scfd:Processing:OpenAi:Models:0` in `appsettings.Local.json` and run
  the `https` profile (`LOCAL_SETTINGS=true`). No keyed `IChatClient` is registered, so a `rental-terms@1` stage with that
  `Model` is refused ([`RentalTermsProcessor.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/RentalTermsProcessor.cs#L29), `IsKeyedService` false). A deployed target
  with the key as a Wheelhouse secret behaves the same way. Only the env-var form (`Scfd__Processing__OpenAi__ApiKey`) works.
- fix: retire `rental-terms@1` together with `AddProcessingModels` and the `Scfd:Processing:OpenAi` section. Backlog "Retire
  legacy paths" ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L397)) already lists v1. While it stays, call it after `Hosting.Configure`.

### 06-2 (medium) The local lanes cannot boot: their compose file gives the host no Files service
- Status: open at HEAD `0401a774`.
- layer: `engineering/deployment/local-lanes`
- where: [`compose.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/local-lanes/compose.yml#L30-L45) maps no `Scfd__Assets__Files__*`, and there is no `env_file:`.
  [`Configurations/HostConfiguration.Extensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.Extensions.cs#L74-L78) binds Files only when `BaseAddress` is set.
  [`ScfdStoreStartupExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdStoreStartupExtensions.cs#L25) · [L67-L74](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdStoreStartupExtensions.cs#L67-L74) throws, reached from
  [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.cs#L65) (lanes run `ASPNETCORE_ENVIRONMENT: Development`).
- reproduction: `engineering/scripts/lanes.sh rebuild`. Each `scfd` container stops at boot with "SCFD uploads each
  publisher's logo to Files … binds no IFileUploadsBroker" and restarts in a loop (`restart: unless-stopped`). `lanes.sh status`
  shows no health. The requirement landed 2026-12-14 (`96bde540`); the lanes compose last changed 2026-11-30.
- fix: map `Scfd__Assets__Files__BaseAddress: ${SCFD_FILES_URL:?…}` and `Scfd__Assets__Files__ApiKey`, as
  [`docker-compose.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/docker-compose.yml#L40-L41) does. Name both in `local-lanes.md` § Env files. The URL must be
  reachable from the lane's network (06-6).

### 06-3 (medium) The event-match advisor spends AI outside the spend guard and the inference log
- Status: open at HEAD `0401a774`.
- layer: `service/Scfd.Infrastructure` (with `packages/Module` Subjects)
- where: `B/service/Scfd.Infrastructure/Subjects/Services/HaikuEventMatchAdvisor.cs:33-35,56,65` calls
  `IAiChatClients.Get(model).GetResponseAsync` twice per advised post. That interface is only "wrapped with OpenTelemetry"
  (`wod-sdk-beta.ai/…/packages/Providers/IAiChatClients.cs:5`). [`SubjectsConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/SubjectsConfiguration.cs#L16-L21)
  composes it. [`SubjectBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Subjects/SubjectBroker.cs#L18-L23) takes no `IProcessingBudget`, and the guard sums only the
  inference log ([`ProcessingBudget.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Budget/ProcessingBudget.cs#L56-L67)). The tag and extraction brokers do take the budget.
- reproduction:
  1. Turn AI on, set `Scfd:Subjects:MatchModel=anthropic/<model>`, and set a `Scfd:Processing:Budget:LimitUsd` that
     `processing budget` already reads as `hard`.
  2. Run `subjects resolve --post <id>` on an event post with a near candidate.
  3. The provider is called twice, no `ai.ai_inferences` row is written for `resolve-event-match`, and `processing budget`
     stays as it was. Tags and extraction are blocked while this path keeps spending.
- fix: call the model through the AI module's model caller, so the inference is logged and costed. Check `IProcessingBudget`
  before advising, as `PostTagsBroker` does. Name the class `EventMatchAdvisor`, since the model is a setting.

### 06-4 (low) The image queue's per-post limit counts media positions, not images
- Status: open at HEAD `0401a774`.
- layer: `service/Scfd.Persistence`
- where: [`PostgresContentSourceAssetRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L51-L57) (queue) and [L95-L99](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L95-L99)
  (claim) number every `base->'media'` item `WITH ORDINALITY`, then filter `type='image' AND position<=limit`.
- reproduction: take a post whose media is `[video, image ×6]` under OLX's `Limit = 6`
  ([`OlxSourceAdapter.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/OlxAdapter/OlxSourceAdapter.cs#L80)). Positions 2-6 queue, and the sixth image (position 7) never queues or is
  claimed. [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L250) · [L263](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L263) promise "first 6 images of a post", "up to its declared limit of
  images per post". OLX posts carry only images today; Instagram carousels mix in video.
- fix: number images only. Apply `WITH ORDINALITY` to the image-filtered elements (a subquery over
  `jsonb_array_elements(...) WHERE value->>'type'='image'`) in both statements.

### 06-5 (low) `B/tools/verify-olx-live.py` fails against the current API
- Status: open at HEAD `0401a774`; the cited reads sit at [L75](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L75) (`family`, `handle`), [L80](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L80) (`robotsPolicy`) and
  [L87-L91](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L87-L91) (`ai`).
- layer: `tools`
- where: [`verify-olx-live.py`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L75) reads `row["family"]` and `row["handle"]`, [L80](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L80) reads `robotsPolicy`, and [L87-L91](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/verify-olx-live.py#L87-L91)
  send and read `"ai"`. `ContentSourceModel` carries `key`, `url`, `platformInstanceType` and `robotsPolicyType`
  ([`ContentSourceModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceModel.cs#L11-L68)). `family` and `handle` went in `1e5b7923` (2026-12-09).
- reproduction: run `SCFD_API_KEY=… python3 tools/verify-olx-live.py --url https://www.olx.uz/… --output /tmp/x.json`
  against a local host. It fails with `KeyError: 'family'` on the first source row. CI stays green, because
  `B/tools/tests/test_verify_olx_live.py` tests only the requester.
- fix: delete the script and its test, since `marketplace setup --profile haven --run` and `pipelines show` already make a
  bounded capture with counters. Then drop [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L61-L63) and
  [`olx-source-review.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/research/olx-source-review.md#L80-L90).

## Plausible

### 06-6 (medium) With the default Files URL, the local compose host either crashes or serves an unsynced registry
- Status: unchanged at HEAD `0401a774`; the run still settles it.
- layer: `engineering/deployment` (and `service/Scfd.Api`)
- where: [`.env.example`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/.env.example#L11) defaults `SCFD_FILES_URL=http://source-files:8080/`. The `scfd` compose
  project ([`docker-compose.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/docker-compose.yml#L8-L57)) has no such service and no external network. Every boot's
  package sync uploads or checks each publisher's logo
  ([`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L21-L45)) before it writes.
- run: `docker compose up` with the `.env.example` default and no Files container, then read the `scfd` log. Either an
  `HttpRequestException` escapes through [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L48) and the container loops,
  or "The content package sync rolled back" is logged and the host serves with no content sources (06-8). Neither reaches
  the quick start in [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L12-L19).
- fix: compose runs or joins a Files service (an external network) under a URL that resolves, and `.env.example` names it.

### 06-7 (low) The queue scan and the claim grow with every post linked since the image cutoff
- layer: `service/Scfd.Persistence`
- where:
  - [`PostgresContentSourceAssetRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L39-L72) expands the media of every live post linked since `collect_after`, once
    per `ScanInterval` (1 min).
  - `:84-109` evaluates a correlated posts × media `EXISTS` for candidate jobs. That includes jobs that can never be claimed:
    gone or merged posts, and posts whose every source is off ([`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L255), "stays queued and unclaimed").
- run: `EXPLAIN (ANALYZE, BUFFERS)` both statements on the Haven snapshot and track the time against the post count.
- fix:
  - Queue images on post write, or keep a high-water mark on `post_links.first_seen_at`.
  - Finish unclaimable jobs: a gone or merged post's job gets an outcome.
  - Index the claim's predicate (`file_id IS NULL`, `retry_at`).

## Design improvements

### 06-8 (medium) The serving boot ignores a failed content package sync
- layer: `service/Scfd.Api` (and `packages/Module`)
- where: [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L48) discards the `Result`.
  [`ScfdContentPackageSyncStartupExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncStartupExtensions.cs#L12) says a failure "is only logged".
- what: the catalog reconcile, the sections and the stage seeds (`:49-51`) then run against an unsynced store. A failure in
  any of those throws and stops the boot, so the failure policy differs step by step.
- related: 04-1 is the exception form, which crashes the boot. 04-3 is the verbs: they ignore the sync too, and also run it
  before parsing, so a usage error (`ocharo bogus`, exit 2) writes first ([`OcharoSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs#L36)).
- fix: one policy for every boot step. Refuse the boot on a sync failure, naming the step and the error.

### 06-9 (medium) No settings root, so `config check` never sees an unknown `Scfd:*` key
- layer: `service/Scfd.Api` and `packages/Hosting`
- where: B has no `AddSettingsRoot` call. `config-check.md` § Unknown keys says "must declare the service's root section with
  the be sdk's `AddSettingsRoot`". Core [`SettingsKeyWalker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Foundation/Configuration/ConfigCheck/SettingsKeyWalker.cs#L22-L39) walks only
  declared roots and the `AddValidatedSettings` sections: `Scfd:Fetch`, `Scfd:Worker`, `Scfd:ServiceAccess`,
  `Scfd:Integrations` and `Scfd:Console`.
- effect:
  - `deploy.yml`'s dead `Scfd:Instagram:*` keys (06-23) and a misspelt `Scfd:Processing:Tags:Enabeld` pass `config check` and
    boot silently.
  - A bad `Scfd:Sources:Audience` throws from `Configure` (`HostConfiguration.cs:33-38`) as a crash, not as a `config-result`
    finding.
- raw reads to turn into records:
  - `Scfd:Sources:Audience` (`HostConfiguration.cs:33`, [`SharedAiConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/SharedAiConfiguration.cs#L83), RealEstate [`PostSearchConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.RealEstate.Api/Configurations/PostSearchConfiguration.cs#L19) · [L38](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.RealEstate.Api/Configurations/PostSearchConfiguration.cs#L38))
  - `Scfd:Processing:Ai:Enabled` ([`SharedAiConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/SharedAiConfiguration.cs#L19))
  - `Scfd:Subjects:MatchModel` ([`SubjectsConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/SubjectsConfiguration.cs#L17))
  - `Scfd:PipelineStages` and `Scfd:Processing:OpenAi` ([`PipelineStageConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/PipelineStageConfiguration.cs#L18) · [L42](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/PipelineStageConfiguration.cs#L42))
  - `Scfd:Operator:ApiKey` and `Scfd:Assets:Files` ([`Configurations/HostConfiguration.Extensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.Extensions.cs#L33) · [L70](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.Extensions.cs#L70) · [L74](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.Extensions.cs#L74),
    Scfd.Api `HostConfiguration.Extensions.cs:65`, [`ContentSourceImagePolicyRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Media/Handlers/ContentSourceImagePolicyRequestHandler.cs#L32))
- sections bound only through `BindConfiguration`, which `config check` never walks: `Scfd:ContentSources`, `Scfd:Subjects`,
  `Scfd:Processing:{Tags,Extraction,Budget,RentalTerms}`, `Scfd:Search` and `Scfd:RunFeed`.
- fix: call `AddSettingsRoot("Scfd")`, register one `AddValidatedSettings` record per section, and make the audience an enum.

### 06-10 (medium) A container-wide mediator switch hides in a sub-registration
- layer: `service/Scfd.Api` and `packages/Hosting`
- where: [`Configurations/HostConfiguration.Extensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.Extensions.cs#L53) sets `ExceptionToResult = false`. Core applies
  every call's `configure` to one options instance ([`MediatorServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Mediator/MediatorServiceCollectionExtensions.cs#L35-L38)), so it also
  switches off the conversion for the Module handlers that Hosting registers ([`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.cs#L38-L41)).
- what: this happens only on the `internal` audience. `public` (`AddPublicCatalog`) and Scfd.RealEstate.Api keep it on.
- effect: the same Hosting controller maps a handler exception, or a timed-out `OperationCanceledException`, differently by
  audience.
- fix: decide once in `Hosting.Configure`, with one `AddMediator` call carrying the option. Scfd.Api then adds only its own
  assemblies.

### 06-11 (low) Report SQL and read models live in the Api project
- layer: `service/Scfd.Api`, `Scfd.Application`, `Scfd.Persistence`
- where: `B/service/Scfd.Api/Pipelines/PostgresPipelineReportRepository.cs`, `Media/PostgresAssetsReportRepository.cs`,
  `Media/ReadProjections/*`, `Media/Models/*` and `Pipelines/Models/*`. The verbs take `NpgsqlDataSource` directly
  ([`Pipelines/PipelinesVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Pipelines/PipelinesVerb.cs#L165-L166), [`Media/AssetsVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/AssetsVerb.cs#L47)).
- rules broken: `clean.md` § Placement wants row repositories in Persistence, and application models and interfaces in
  Application. `contract-first.md` wants a contract for every repository.
- fix: `IAssetsReportRepository` and `IPipelineReportRepository` go in `Scfd.Application`, their Postgres implementations in
  `Scfd.Persistence`, and the models in Application. Move `Configurations/VerbArguments.cs`, which is not configuration,
  beside the verbs.

### 06-12 (low) The Files check sits in the store boot, so the search-only host needs Files too
- layer: `packages/Module` and `packages/Hosting`
- where: `RequireFiles` ([`ScfdStoreStartupExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdStoreStartupExtensions.cs#L25) · [L57](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdStoreStartupExtensions.cs#L57) · [L67-L74](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdStoreStartupExtensions.cs#L67-L74)) runs in `MigrateScfdOnStartupAsync`
  and `VerifyScfdStoreAsync`. Scfd.RealEstate.Api calls both ([`HostConfiguration.RealEstate.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Configurations/HostConfiguration.RealEstate.cs#L53-L61))
  but never declares a publisher.
- evidence: its E2E fixtures have to add fake Files just to boot ([`PostSearchEndpointTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L99) · [L194](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L194) · [L311](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/PostSearchEndpointTests.cs#L311)).
- fix: check for Files where logos are uploaded, at the Scfd.Api package sync startup, not in the store boot.

### 06-13 (low) Scfd.RealEstate.Api: undeployed, with host-specific code in the shared package
- layer: `service/Scfd.RealEstate.Api` and `packages/Hosting`
- state: no `deploy.yml` service, Dockerfile, launch profile or ports.md slot. There is no appsettings, so `AllowedHosts` is
  unset. It needs Files to boot (06-12). It is the only server for `AddScfdRealEstateClient`
  ([`ScfdClientServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Client/ScfdClientServiceCollectionExtensions.cs#L36-L45)).
- code it holds in `packages/Hosting`: `HostConfiguration.RealEstate.cs` and `Search/Models/PostSearchParameters.cs`.
- drift from Scfd.Api: `ProcessingBudgetOptions` is bound without `ValidateOnStart`
  ([`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.RealEstate.Api/Configurations/HostConfiguration.cs#L23), against Scfd.Api's [`ProcessingBudgetConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/ProcessingBudgetConfiguration.cs#L9)),
  and the mediator option differs (06-10).
- open decision: backlog "Retire legacy paths" ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L397)).
- fix: fold the routes into Scfd.Api (one deployed host) and delete the project and its Hosting-only code.

### 06-14 (low) The worker's waits are validated but can never be configured
- layer: `service/Scfd.Api` and `Scfd.Infrastructure`
- where: [`Configurations/HostConfiguration.Extensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.Extensions.cs#L71-L79) calls `AddValidatedOptions<ContentSourceAssetWorkerOptions>(null, …)`.
  Core fills it from code only, with no section ([`OptionsRegistrationExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Foundation/Options/OptionsRegistrationExtensions.cs#L24-L38)).
- what: the eight `> 0` rules check constants, and a test pins the defaults
  ([`ContentSourceAssetsTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdSources.Tests.E2E/ContentSourceAssetsTests.cs#L114)).
- fix: make them constants on the worker and drop the rules.

### 06-15 (low) VerbGuard's unknown-word refusal now duplicates core
- layer: `service/Scfd.Api`
- where: [`VerbGuard.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/VerbGuard.cs#L127-L130) says "Stands in for core: drop it once ServiceHost refuses…". Core has done
  so since `v11.0.42-beta` ([`Core:ServiceHost.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Meta/ServiceHost.cs#L123-L127), `8bd72d4c`), and SCFD pins 11.0.45.
- what: two owners for one rule. Core lacks only `--help`/`-h`, which it would serve.
- fix: drop the stand-in and keep `help`, `--help` and `-h`. Update [`HostVerbGuardTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/HostVerbGuardTests.cs#L17-L34) and
  [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L636) · [L654](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L654).

### 06-16 (low) Per-verb store-error catches bypass VerbGuard
- layer: `service/Scfd.Api`
- where: [`Processing/ProcessingVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Processing/ProcessingVerb.cs#L55), [`Marketplace/RentalTermsPromptVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Marketplace/RentalTermsPromptVerb.cs#L121), [`Tagging/PostTagsVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Tagging/PostTagsVerb.cs#L63),
  [`Subscriptions/SubscriptionsVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Subscriptions/SubscriptionsVerb.cs#L93), [`Subjects/SubjectsVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Subjects/SubjectsVerb.cs#L76), [`Extraction/PostExtractionVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Extraction/PostExtractionVerb.cs#L70) and
  [`Media/AssetsVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/AssetsVerb.cs#L56).
- what: each prints its own text ("The store could not be reached…"), though [`VerbGuard.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/VerbGuard.cs#L89-L97) owns that mapping.
  [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L635) promises one form.
- fix: delete the per-verb catches.

### 06-17 (low) The image policy endpoint checks "operator" by hand and reports a flag that is always true
- layer: `service/Scfd.Api` and `Scfd.Infrastructure`
- where:
  - [`ContentSourceImagePolicyController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/ContentSourceImagePolicyController.cs#L19) · [L25](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/ContentSourceImagePolicyController.cs#L25) · [L34](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/ContentSourceImagePolicyController.cs#L34) pairs the `TenantsManage` policy with a manual
    `IsOperator` check.
  - `HasFilesConfigured` ([`ContentSourceImagePolicyRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Media/Handlers/ContentSourceImagePolicyRequestHandler.cs#L32)) reads
    raw `IConfiguration` and is always true on a booted host, since Files is required.
  - The no-Files branch in `HostConfiguration.Extensions.cs:67-68` serves only test hosts.
- fix: use `AccessPolicies.Operator`, and drop the field and the branch.

### 06-18 (low) `AddInferenceLog` strips AI registrations by assembly guess
- layer: `service/Scfd.Api`, with a candidate for `wod-sdk-beta.ai`
- where: [`SharedAiConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/SharedAiConfiguration.cs#L98-L111).
- risk: an AI release that registers a call-side service from another assembly leaks it in silently.
- fix: the AI SDK ships a read-only `AddAiInferenceLog()`, and SCFD calls it.

### 06-19 (low) The console build chain deviates from single-host serving without saying so
- layer: `service/Scfd.Api` and the repo docs
- where: B has no `BuildSpa` target or `deploy` script, and [`Scfd.Api.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Scfd.Api.csproj#L17) removes `wwwroot/**`.
  `single-host-serving.md` § Parts requires both.
- what: the image follows the convention's container-stage path, and a backend build serves no console
  ([`architecture.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L105)).
- fix: record the delta (Vite in development, the image's Node stage in builds) in `engineering/development/backend-guidelines.md`.

### 06-20 (low) `deploy.yml` change paths miss the image's `.dockerignore`
- layer: `engineering/deployment`
- where: [`deploy.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L45-L48) lists neither `codebase/.dockerignore` nor
  `engineering/codebase/.dockerignore`.
- effect: that file decides what enters the image (tests, `appsettings.Local.json`), yet a change to it rebuilds nothing.
- fix: add `codebase/.dockerignore` to `paths`.

### 06-21 (low) Two tools have outlived their place
- layer: `tools`
- ListingReplay:
  - It was a one-off for `housing-listing-analysis-2026-11`.
  - [`ListingReplay/Program.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tools/ListingReplay/Program.cs#L4-L8) requires all three cohorts, Joymee included, which is no longer registered.
  - CI still compiles it (`--solution`).
  - fix: delete it. Its output, `listing-replay.json`, already lives in research.
- InterfaceDocumentation:
  - It now holds two workspace-wide analyzers: WODDOC001 (inheritdoc) and WODDOC002 (the comment budget).
  - [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L358) notes there is no SDK check yet, and the project name no longer covers WODDOC002.
  - fix: move both into a core analyzer package (sdk-extraction: generic goes to the SDK).

### 06-22 (low) The stage-seed warning names no entry
- layer: `service/Scfd.Api`
- where: [`PipelineStageConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/PipelineStageConfiguration.cs#L57).
- what: "No unique registered source section matches a Scfd:PipelineStages entry." says nothing about which entry, so with
  several seeds an operator cannot tell which one missed.
- fix: log the entry's index and its `PipelineId`, `Source` and `SectionUrl`.

## Doc drift

### 06-23 (medium) Instagram is documented as live on the deployed host
- what: no host calls `AddScfdInstagram`. It was dropped in `c6d3d9a4` (2026-12-09), and re-registration is planned
  ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L285), [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L602)). 05-22 covers `sources.md`; the files below are this area's.
- where:
  - [`deploy.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L68-L73) declares `Scfd:Instagram:*`.
  - [`docker-compose.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/docker-compose.yml#L49-L51), [`.env.example`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/.env.example#L22-L25) and [`local-lanes/compose.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/local-lanes/compose.yml#L37-L43) pass the keys.
  - [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L28) · [L41](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L41) · [L519](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L519) · [L747](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L747) and [`local-lanes.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/local-lanes/local-lanes.md#L29) · [L97-L122](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/local-lanes/local-lanes.md#L97-L122) describe them.
  - `instagram.md`: the whole doc. `:176-183` tells operators that `ocharo setup … --instagram-hourly` provisions channels. It
    provisions none: `OcharoRegisteredSources.Current` holds only `Other` channels
    ([`OcharoRegisteredSources.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoRegisteredSources.cs#L12-L14)). `:122` says the image "serves the API"; it serves the console
    ([`Dockerfile`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/Dockerfile#L68)).
- fix: drop the keys from all four files. Mark `instagram.md` as parked until Instagram is registered again.

### 06-24 (medium) Unregistered readers are documented as provisioned, and the documented commands fail
- what: the registered sets are Afisha ([`OcharoRegisteredSources.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoRegisteredSources.cs#L12-L14)) and OLX
  ([`MarketplaceRegisteredSites.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceRegisteredSites.cs#L9)).
- reproduction:
  - `ocharo setup --publisher afisha --publisher anons --publisher caex --publisher uzexpocentre --selector` ([`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L179),
    [`local-lanes.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/local-lanes/local-lanes.md#L70)) exits 1 with "No selected collector for anons, caex, uzexpocentre"
    ([`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L93-L99)).
  - `marketplace setup --profile haven` provisions only OLX ([`MarketplaceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L73)). The documented BirBir and Domtut
    import route ([`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L309-L317) · [L339](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L339) · [L365-L368](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L365-L368)) therefore finds no search.
  - `pipelines pace --source site/www.olx.uz` ([`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L378)) exits 1 with "No source matches", because sources resolve
    by id or key ([`PipelinesVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Pipelines/PipelinesVerb.cs#L605-L616)). The key is `olx_uz_website`.
- other stale lines:
  - [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L50) · [L60](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L60) · [L175](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L175) · [L461](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L461)
  - the seed example `"Source": "birbir_uz_website"` (`:584`)
  - [`local-lanes.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/local-lanes/local-lanes.md#L17) · [L82](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/local-lanes/local-lanes.md#L82)
- fix: describe the registered set and link `package-registry.md` § Source readers for the rest.

### 06-25 (low) `deployment.md` restates verb and route shapes that have since changed
- pipelines verb ([L382-L427](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L382-L427) · [L457](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L457)):
  - `kind` is now `type`, `mode` is `modeType`, and `byKind` is `byType`.
  - `state`/`pauseReason` are now `status`/`pauseReasonType`.
  - `trigger` is now `triggerType`, `lastChallengeKind` is `lastChallengeType`, and the `"tenant"` key is gone.
  - The lead doc [`pipelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Pipelines/pipelines.md#L29-L151) already has the new names.
- setup verbs: `ocharo setup` and `marketplace setup` print `runs[].type`, not `kind` ([`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L193);
  [`OcharoSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs#L89), `MarketplaceSetupVerb.cs:80`).
- assets report ([`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L291-L296)):
  - It has no `url` per source.
  - `favicon.copied` is actually `favicon.isCopied` ([`Media/AssetsVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/AssetsVerb.cs#L96) · [L104](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/AssetsVerb.cs#L104)).
  - Contacts are read by `type`, not `kind` ([`Media/PostgresAssetsReportRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Media/PostgresAssetsReportRepository.cs#L54-L55)).
- HTTP setup body: `selector` is `shouldSetSelector` ([`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L211);
  [`OcharoSetupRequest.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/ApiOperations/Ocharo/Models/OcharoSetupRequest.cs#L15)).
- fix: link each verb's lead doc and stop restating its output there (one owner per rule). Correct the rest.

### 06-26 (low) The verb index states rules the code no longer follows
- [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L646): a first argument holding `=` or starting with `/` is refused with exit 2, not treated as a host
  setting ([`HostVerbGuardTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.E2E/HostVerbGuardTests.cs#L67-L76); [`Core:ServiceHost.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Meta/ServiceHost.cs#L123-L127)).
- `:605`: "one JSON object on the last stdout line" is false for `sources processing --list`, which prints one text line per
  source ([`ContentSourcesVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Sources/ContentSourcesVerb.cs#L66)), and for `subjects show/search/posts/calendar`, which print a
  JSON document (`Subjects/subjects.md`).
- `:635`: the uniform store-error line is false (06-16).
- `:654`: the "stands in for core" note is false (06-15).

### 06-27 (low) Smaller drift
- [`deploy.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L9-L10): "appsettings.Development.json holds defaults only". The repo has no such file; `appsettings.json` is
  the only tracked one.
- [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L525): "CI runs the whole solution's tests". It runs a hand list (04-2).
- [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L528-L530) · [L738](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L738): says a target "sets" `AllowedHosts` and the trusted proxies. Wheelhouse derives them
  (`conventions/deployment/descriptor/deploy-descriptor.md:435`).
- [`Sources/sources.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Sources/sources.md#L29): the example key `afisha_uz_website` is `afisha_website`
  ([`AfishaContentPackage.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Afisha/Declarations/AfishaContentPackage.cs#L20)).
- [`ai-operations.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/ai-operations.md#L41): `--source <id|family/handle>` is now `<id|key>`.
- [`olx-source-review.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/research/olx-source-review.md#L80-L90): uses `HARVEST_API_KEY`, `Harvest__Worker__Enabled` and `harvest-adapters.backend-services`.
  This is moot if 06-5 deletes the script.
- [`deployment.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deployment.md#L3): "Last updated: 2026-12-10", though `762edc5a` changed it on 2026-12-14.

### 06-28 (low) The port ledger misnames SCFD's ports (outside R)
- where: `wod-ws/conventions/deployment/hosting/ports.md:66-67` names `harvest` (8396/8397) and `harvest-adapters` (8400/8401).
- what SCFD uses: 8400/8401 in [`launchSettings.json`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Properties/launchSettings.json#L8) and in the Vite proxy
  ([`scfd.frontend-services/apps/web/vite.config.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/vite.config.ts#L83)), and 8397 in [`docker-compose.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/docker-compose.yml#L33).
- Scfd.RealEstate.Api has no slot.
- `ai`'s Vite port 8396 (`:69`) collides with `harvest`'s https port 8396.
- fix: one `scfd` row listing the ports it uses. Owner: wod-ws conventions.

### 06-29 (low) `deploy.yml` declares some AI model routes and not others
- what: it declares the tags and extraction routes ([`deploy.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L80-L87)). It does not declare
  `Scfd:Processing:RentalTerms:Models:0`, which Haven's v2 terms need ([`olx-ai.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/olx-ai.md#L22)), or `Scfd:Subjects:MatchModel`
  (`subjects.md:22`). Each must be typed as an owner key.
- fix: declare both, empty by default.

## Missing tests

- 06-30 (Integration, `Scfd.Tests.Integration/Subjects`): the event-match advisor under a `hard` budget makes no call and
  writes no inference. When open, its spend shows in `processing budget` (06-3). Today no test exercises `HaikuEventMatchAdvisor`.
- 06-31 (E2E, `ScfdSources.Tests.E2E/ContentSourceAssetsTests`): the favicon path has no test. Cover:
  - discovery through `link rel=icon` and `apple-touch-icon`
  - SVG skipped
  - the `/favicon.ico` fallback order ([`ContentSourceAssetWorker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Media/BackgroundServices/ContentSourceAssetWorker.cs#L122-L155))
  - the 512 KiB limit
  - queueing only for web sources that have a pipeline, behind the catalog gate
- 06-32 (E2E, ContentSourceAssetsTests): a post with videos before its images still queues its first N images (06-4).
- 06-33 (E2E, `ScfdSources.Tests.E2E`): a serving boot whose package sync fails (fake Files declining) refuses, and so do
  `ocharo setup` and `marketplace setup` (06-8, 04-3).
- 06-34 (E2E, `Scfd.Tests.E2E/DeploymentVerbsTests`): `config check` reports an unknown `Scfd:*` key, and a bad
  `Scfd:Sources:Audience` as a finding (06-9).
- 06-35 (E2E): a host built with the OpenAI settings in its target or local file registers the keyed client (06-1). Retiring
  v1 makes this moot.
- 06-36 (Deployment job, `release.py validate` or a repo check): every `required: true` key in `deploy.yml` is mapped by both
  compose files (06-2 would have failed it).
- 06-37 (Unit, a new `InterfaceDocumentation.Tests`): WODDOC001 and WODDOC002 have no tests. Cover: the gate property,
  `<inheritdoc/>` at root only, the 120-code-point count, an unclosed tag, and a `///` in a project with no doc file.
- 06-38 (E2E): Scfd.RealEstate.Api boots without Files once 06-12 lands (if the host is kept).

## False positives

- 06-39 `/health` fails when the database is down. This is intended: [`deploy.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L19-L34) treats "the database answers" as the
  dev check, and the SDK's readiness split is opt-in ([`Core:ApiDefaultsExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Meta/ApiDefaultsExtensions.cs#L221-L233)).
- 06-40 The asset route checks no tenant ownership. Sources and posts are one shared pool, and `GET /api/posts/{id}` is gated
  by `posts:read` alone too ([`PostsRequestHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ApiOperations/Posts/Handlers/PostsRequestHandler.cs#L31-L38)).
- 06-41 `ContentSourceMediaRules` reads `rules` and `expiresAt` outside its lock. Only the single hosted worker uses this
  singleton, so there is no concurrent reader, and a refresh is serialized by the `SemaphoreSlim`.
- 06-42 Two replicas copy the same image: no. The claim is one `UPDATE … FROM (… FOR UPDATE OF a SKIP LOCKED LIMIT 1)` that
  pushes `retry_at` out 15 min ([`PostgresContentSourceAssetRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L84-L111)). A crash between upload and finish reuses
  the idempotency key, which is the asset id ([`ContentSourceAssetWorker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Media/BackgroundServices/ContentSourceAssetWorker.cs#L109)).
- 06-43 The HTTP Ocharo setup does not run the package sync first. Correct: the serving boot already ran it.
- 06-44 A null `PostPresets` reaches `command.PostPresets!`: no. The validator refuses null
  ([`SaveContentSourceImagePolicyCommandValidator.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Infrastructure/Media/Validators/SaveContentSourceImagePolicyCommandValidator.cs#L14)), and Hosting registers the validating interceptor.
- 06-45 `isEnabledByDefault: false` on both analyzers: `B/.editorconfig:4,8` raises them to `error`. The net11.0 analyzer
  target loads in `dotnet build`'s compiler, which is the gate.
- 06-46 `migrate` with no sub-command in [`deploy.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L14): core treats it as apply ([`Core:MigrateCommandHostTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Migrations.Tests/Tests/MigrateCommandHostTests.cs#L80)).
- 06-47 Local boot applies the SCFD set before the `ai` set, and SCFD migrations read `ai.*`. They are guarded by
  `to_regclass` ([`036-scfd-data-keys/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/036-scfd-data-keys/Apply.sql#L22-L26)).
- 06-48 `appsettings.json` allows only loopback hosts. Wheelhouse derives the deployed `AllowedHosts`; see 06-27 for the doc.
- 06-49 Instagram media fetched with robots ignored: covered as acceptable by 05. The public audience syncing OLX and Afisha
  is 05-7, not repeated here.

## Checked, nothing found

- Startup order (`HostConfiguration.cs:44-54` over Hosting `HostConfiguration.cs:55-94`):
  - migrate (local) or verify (deployed)
  - the distributed cache set when identity is on
  - the `ai` set (local only)
  - the package sync, the catalog reconcile, the sections and the stage seeds
  - the AI API map
  - Hosted workers start only at `RunAsync`, after all of these ([`Core:ServiceHost.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Meta/ServiceHost.cs#L133-L137)). The config check runs before
    `configureApp`.
- Ocharo routes (`Ocharo/OcharoController.cs`): operator-only through `tenants:manage`, which no tenant key or browser session
  can hold ([`CallerResolver.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Registration/Access/CallerResolver.cs#L79-L80), [`ScfdScopeConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Tenants/ScfdScopeConstants.cs#L37)). The Marketplace, Processing, AI API (`AccessPolicies.Operator`)
  and asset routes have consistent policies.
- Host verbs: the `ocharo`, `marketplace`, `pipelines`, `subscriptions`, `sources`, `post-tags` and `assets` parsers, and their
  usage/refusal exit codes. `subscriptions` strictly rejects unknown selector JSON and redacts contacts in titles
  (`SubscriptionsVerb.cs:42-45,560-586`).
- wwwroot serving: SDK `SpaHosting` with COEP off (`HostConfiguration.cs:58-62`). The Dockerfile copies `apps/web/dist` into
  `/app/wwwroot` ([`Dockerfile`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/Dockerfile#L68)), and `.dockerignore` keeps `appsettings.Local.json`, `.env*` and the tests out.
- Clean-Arch dependency direction: Domain references nothing; Application references Domain and Abstractions;
  Infrastructure and Persistence reference Application and Domain, not each other; Api composes them. Handlers are in
  Infrastructure, contracts in Application, and the worker in Infrastructure `BackgroundServices/`.
- Persistence: the image policy repository (a singleton row) and the queue repository's `FinishAsync`/`FindAsync` guards
  (`file_id IS NULL`, source-scoped find). Destination policy: https, default port, no userinfo, declared domain or
  subdomain only, Meta CDN for Instagram.
- Secrets: no secret in `appsettings.json` or `launchSettings.json`. `deploy.yml` marks the database, Files, proxy, AI,
  Identity and Instagram secrets `secret: true`. `marketplace setup` prints an issued key on stdout only. VerbGuard's store
  line carries the database message, never the connection string. The Dockerfile mounts the packages token as a BuildKit
  secret.
- Logging: Serilog is the SDK's. `logs/` is ignored (`.gitignore:12`) and kept out of the image (`.dockerignore`).
- `B/tools/run-backend-tests.py`: TRX parsing, completeness checks, a per-project results directory, and a solution filter for
  several projects. It is used by every CI backend job. Its gaps in coverage are 04-2.
- `deploy.yml` keys against code: every key except `Scfd:Instagram:*` binds (`ScfdServiceAccessOptions`, `ScfdIntegrationOptions`,
  `PostTagsOptions`, `PostExtractionOptions`, `ProcessingBudgetOptions`, `SubjectOptions`, `ScfdConsoleOptions`, `Identity:Client`,
  `DataProtection:KeysPath`). The `migrate`, `configCheck` and `verify` commands are valid.
- Dockerfile: restore takes the secret only for the restore step, publish runs `--no-restore`, `APP_VERSION` reaches `Version`
  through [`Directory.Build.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L67), and the keys folder is owned by `app`.
