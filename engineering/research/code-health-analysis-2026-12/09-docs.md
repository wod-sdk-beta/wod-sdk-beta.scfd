# 09 docs -- SCFD documentation

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

## Summary

- Verdict: the entry docs (CLAUDE.md, README, file-references) and the architecture set lag three recent moves: the Collection/ECA split, the 088 permission drop and the 090 content-source rename. Relative links are sound (0 dead outside research). Most of the drift sits in claims, names and inventories.
- Top risk 1: CLAUDE.md gives agents three incompatible source-pause rules (09-10). Docs also disagree on whether a challenger may exist (09-D2).
- Top risk 2: a test tier no gate runs (09-1), and a migration that breaks the documented PostgreSQL 16+ floor (09-2).
- Top risk 3: the package inventory is kept in 7 docs and each one drifted differently. README advertises dead and unpackable packages (09-11..09-13, 09-P1).
- Counts: Confirmed 2 · Plausible 1 · Design 5 · Doc drift 19 · Missing tests 2 · False positives 7.

---

## Confirmed defects

### 09-1 (medium) -- `Eca.Registration.Tests.Unit` runs in no gate
- Status: open at HEAD `0401a774`; the lead doc merges it with 07-1 and 04-2.
- Layer: `.github/workflows` (`publish-docker-image.yml`, `publish-packages.yml`).
- Where: [`publish-docker-image.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-docker-image.yml#L48). The unit job lists 14 tiers, including every other `to-extract` tier, but not `to-extract/eca/tests/Eca.Registration.Tests.Unit`. The package gate at [`publish-packages.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-packages.yml#L121) lists the same set and also omits it. Only the nightly, non-gating [`core-latest.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/core-latest.yml#L55) (`dotnet test Scfd.BackendServices.slnx`) runs it.
- The tier was added by 0a54f501 and holds 17 cases (`ContentPublisherSyncServiceTests` 7, `ContentSourceSyncServiceTests` 6, `ContentSourceCategorySyncServiceTests` 4). They cover the startup sync, the code that review C's C-C1/C-C3 found defects in.
- Docs claim full coverage: [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L72) says "Unit builds the solution and runs unit and architecture tests", and [`sources-family.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/sources-family.md#L159) says the package gate runs "the `Eca` ... unit ... tiers".
- Reproduction: make `ContentSourceSyncService` return the wrong plan. `Backend unit` stays green and so does the package gate; only the next nightly `core-latest` turns red, and it is not a gate.
- Fix: have `tools/run-backend-tests.py --solution` select every `*.Tests.Unit` / `*.Tests.Architecture` project in the slnx by pattern, and give both workflows that one selector. A new tier then cannot be left out by hand.

### 09-2 (medium) -- Migration 090 needs PostgreSQL 18; the docs promise 16+
- Status: open at HEAD `0401a774`; the lead doc merges it with 03-D8.
- Layer: `packages/Module` (migrations, boot self-test) and docs.
- Where: [`090-content-source-rename/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L51) runs `UPDATE scfd.content_source_settings SET id = uuidv7()`. `uuidv7()` is a built-in only from PostgreSQL 18; [`055-post-source-publisher-required/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/055-post-source-publisher-required/Apply.sql#L41) also calls it, but only inside a loop.
- Migration `079-source-asset-uuid-v7` created `scfd.new_uuid_v7()` precisely so that PostgreSQL 16 works ("PostgreSQL 16 supplies the random bytes ..."), and the runtime code uses that function ([`PostgresContentSourceAssetRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Persistence/Media/Repositories/PostgresContentSourceAssetRepository.cs#L31)).
- Docs: [`product.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/product.md#L81), [`architecture/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L216) and [`backend-guidelines.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/backend-guidelines.md#L23) all say "PostgreSQL 16+". The boot self-test checks UTF-8 and `pg_trgm` but not the server version ([`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L216-L218)).
- Reproduction: run a Form 1 host (`AddScfd()` + `MigrateScfdOnStartupAsync()`) on `postgres:16-alpine` with a fresh database. 090's DO block reaches line 51 (the column does not exist yet), and PL/pgSQL fails with `function uuidv7() does not exist`. Boot stops.
- Every tier and compose file runs `postgres:18-alpine`, so nothing catches this (see 09-M2).
- Fix: make PostgreSQL 18+ the stated floor in one place, and have the boot self-test refuse an older server with a clear error. Then update the three docs. (The other option, switching 090 to `scfd.new_uuid_v7()`, edits an applied migration.)

---

## Plausible

### 09-P1 (medium) -- No packable package can pass the release check, so README's install lines cannot work
- Status: unchanged at HEAD `0401a774`; the run still settles it. Same cause as 04-D2.
- Layer: release (`engineering/scripts/verify-release-packages.sh`, `publish-packages.yml`) and `README.md`.
- Where: these packable projects all reference non-packable `*.ToExtract` projects:
  - `Scfd.Abstractions` references `Eca.Abstractions.ToExtract` (`B/packages/Abstractions/*.csproj`).
  - `Scfd.Module` references `Eca.Aggregates`, `Eca.Registration`, `Eca.Persistence` and `Eca.SocialMedia.Abstractions` `.ToExtract`.
  - `Scfd.Collection.Abstractions`, `Scfd.Collection` and `Scfd.Sources.Olx` reference `Eca.Abstractions.ToExtract`.
- [`verify-release-packages.sh`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/scripts/verify-release-packages.sh#L62-L65) rejects any nuspec with a `*.ToExtract` dependency. [`README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L26-L38) still lists 12 NuGet artifacts with `dotnet add package` lines.
- Run to confirm: `bash engineering/scripts/pack-smoke.sh` (or a manual `publish-packages.yml` dispatch). Expect the verify step to reject `Scfd.Abstractions` and the others.
- Publishing is paused (2026-12-11), so nothing is live today.
- Fix: README's Artifacts section should say that no package installs until the to-extract repos are extracted, and list only the image as live. The packages stay unpackable until extraction, per domain-structure § To extract.

---

## Design improvements

### 09-D1 (medium) -- The source state model contradicts the 2026-12-14 rule
- Layer: `packages/Abstractions`, `packages/Module` (Registration), `sources/Module`, `contract.md`.
- The rule (`CLAUDE.md:48-50`): a source is on or off, an operator pauses pipelines and never a source, and an unblockable source turns off after repeated failures.
- The code instead:
  - Keeps an operator source pause: [`ContentSourceStatus.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceStatus.cs#L9-L10) (`Paused`, "The operator paused the source") and `ContentSourceRegistration.IsPaused` ([`ContentSourceRegistration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceRegistration.cs#L15)).
  - Writes that pause at declaration ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L235) · [L276](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L276)), and the provisioners carry it forward ([`MarketplaceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L238), [`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L156)).
  - Has no source auto-off: `PipelineAutoOff` turns off a pipeline's schedules ([`PipelineAutoOff.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/PipelineAutoOff.cs#L14) · [L108](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/PipelineAutoOff.cs#L108)).
  - Has no "challenger".
  - Still has a route that writes source on/off, the catalog switch `PUT api/content-sources/catalog/{key}` ([`ContentSourceCatalogController.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Hosting/Sources/Controllers/ContentSourceCatalogController.cs#L38)). The rule should say whether this is the "on/off" it means.
- [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L56-L64) documents the source pause as current.
- Fix (final shape):
  - A source's state is the catalog on/off plus `Retired`.
  - Drop `ContentSourceStatus.Paused` and `ContentSourceRegistration.IsPaused`, and the never-written `Unavailable`, `PreviewUnavailable` and `QuotaExhausted` (backlog parked DOMAIN-05).
  - Write the failure-driven turn-off as a source rule only once the challenger decision (09-D2) is made.
  - Rewrite [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L56-L64) to match.

### 09-D2 (medium) -- Three incompatible challenge postures, with no decision recorded
- Layer: docs (`CLAUDE.md`, `rules.md`, `blockers.md`, `backlog.md`, `product/context.md`).
- Posture A, never submit or route around a challenge: [`rules.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/rules.md#L9-L10) ("Never add an automatic route change, a challenge submission ..."), [`product.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/product.md#L70), [`architecture/contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L145-L148).
- Posture B, resolvers: `engineering/architecture/blockers/blockers.md:31-59` (Cloudflare interstitial -> browser renderer -> another egress; Turnstile -> CAPTCHA solver; login wall -> account session) and backlog Iteration 53 ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L180-L191), "Wire the CAPTCHA solver, the browser renderer, egress switching and account sessions").
- Posture C, remove the solver and IP pools: backlog `S34` ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L370)) and the parked `SOURCES-16`.
- `CLAUDE.md:48-49` ("one the challenger can't unblock") assumes B.
- Fix: the developer picks one posture. Record it once in `product/context.md` § Decisions, state it in one rule line (CLAUDE.md, pointing to product.md § Source posture), and delete the losing rows (S34 or Iteration 53) and the losing doc passages. Needs the developer.

### 09-D3 (medium) -- The package inventory is kept in seven places, and each drifted differently
- Layer: docs; a check in `tests/Scfd.Tests.Architecture` or the Release scripts job.
- The seven: `README.md` § Artifacts, [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L24) and [L41-L45](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L41-L45), `.claude/rules/file-references.md` § Source projects, [`architecture.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L28-L48), [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L7-L63), `engineering/architecture/package-registry.md`, and `engineering/development/sources-family.md`. The `Directory.Build.props` header is an eighth.
- 09-11 to 09-14 list the drift.
- Fix:
  - Make `package-registry.md` the only list of packages, references and packability. The other docs give one line and a link.
  - Add a test that reads the csproj graph and `IsPackable` and fails when a registry row's References or "packed" claim disagrees with it.

### 09-D4 (low) -- The source posture is stated in eight places, and they disagree
- Where: [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L46-L47), [`README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L83-L86), [`product.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/product.md#L63-L73), [`rules.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/rules.md#L9-L10), [`architecture.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L52-L57), [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L145-L154), [`context.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/context.md#L36), `blockers.md`.
- They differ on whether a challenge pauses the "source", the "host lane" or "the blocked level", and on whether "permission" still exists.
- Fix: keep the rule in `product/product.md` § Source posture. The others carry one line and the link.

### 09-D5 (low) -- Missing or empty lead docs under the repo-structure § Documents rule
- `product/features/` holds only `.gitkeep` (since the scaffold, cc062533). `repo-structure.md:100` says "must omit a folder that has nothing to hold". [`file-references.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.claude/rules/file-references.md#L13) still routes "One feature's spec" there, while the backlog's Features table ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L336-L347)) points specs at `engineering/development/*.md`.
  - Fix: delete the folder and the row, or move the feature specs into it.
- `B/service/Scfd.Api/` (49 files, 11 verbs) has no lead doc at its root. Only 5 verb folders have one (`Pipelines`, `Sources`, `Subjects`, `Subscriptions`, `Tagging`). `service/Scfd.{Application,Domain,Infrastructure,Persistence,RealEstate.Api}` have none.
  - Fix: add one lead doc per deployable host (`scfd-api.md`, `scfd-real-estate-api.md`) naming its Clean projects and its verbs, each verb linked to the dev doc that covers it.

---

## Doc drift

### 09-10 (high) -- CLAUDE.md contradicts itself, and the code, on what a challenge pauses
- Layer: `CLAUDE.md`, `engineering/development/rules.md`.
- [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L46-L47) says "a challenge, block or rate limit pauses the source", and [`rules.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/rules.md#L9-L10) says the same.
- `CLAUDE.md:48-50` (2026-12-14) says "A source is on or off ... An operator pauses pipelines, never a source".
- The code pauses the host lane: [`SourceFetchHandler.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L259) · [L268](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L268) call `RecordPauseAsync(host, …)` ([L417](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Collection/Fetching/SourceFetchHandler.cs#L417)) into `host_state`/`host_lane`. [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L61-L62) agrees with the code: "pauses the host or its lane ..., never the source state".
- The "turns off after repeated failures" half describes `PipelineAutoOff`, which acts on a pipeline's schedules, not a source ([`PipelineAutoOff.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Engine/PipelineAutoOff.cs#L108)). There is no challenger.
- Impact: CLAUDE.md is read on every agent start, so agents get two opposite rules about the same state.
- Fix:
  - [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L46-L47) and [`rules.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/rules.md#L9-L10) should read: "a challenge, block or rate limit pauses the host lane (`scfd.host_state`, `scfd.host_lane`), never the source".
  - Reword `CLAUDE.md:48-50` to what is built ("operators pause pipelines; failed runs turn a pipeline's schedules off; a source is only turned on or off in the catalog"), with code tasks per 09-D1 and 09-D2.
  - Bump `rules.md` from its 2026-11-12 date.

### 09-11 (medium) -- README advertises dead and unpackable packages
- Layer: `README.md`.
- [`README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L32-L33): `WoD.Sdk.Beta.Be.Scfd.Sources.Abstractions` and `.Sources.Aggregates` no longer exist; the content moved to `to-extract/eca`, and `B/sources/{Abstractions,Aggregates}` hold only untracked `obj/`.
- [`README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L38): `Eca.SocialMedia.Abstractions.ToExtract` is listed with an install line, but it is `IsPackable false` (its csproj, line 11) and holds no type (its own README).
- `Scfd.Sources.Olx` is packable ([`Directory.Build.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L6-L8)) but not listed.
- [`README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L107) still says "sources/ (Sources family NuGet; ...)", and the layout omits `delivery/` and `to-extract/`.
- Fix: rebuild the table from package-registry.md (09-D3), and add the 09-P1 note.

### 09-12 (medium) -- The agent lookup docs name dead paths and wrong packability
- Layer: `CLAUDE.md`, `.claude/rules/file-references.md`, `engineering/architecture/architecture.md`, `engineering/codebase/codebase.md`.
- [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L24):
  - Labels `to-extract/eca/packages/{Abstractions,Aggregates}`, `.../SocialMedia` and `to-extract/omd/...` "(NuGet ...)", though every `to-extract` csproj sets `IsPackable false`.
  - Omits `delivery/Abstractions` (a packable family), `to-extract/{be,countries,platforms,posts}` and `eca/packages/{Domain,Persistence,Registration,Testing}`.
- [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L31): "The contract lives in `packages/Abstractions`" -- the fetch, challenge, render and reader seams live in `B/sources/Collection.Abstractions`.
- `file-references.md`:
  - `:59`: `packages/Abstractions` holds "capability seams, `Capture`". In fact `Capture` is `B/sources/Collection.Abstractions/Readers/Capture.cs`.
  - `:66`: Ore.Urls is "used by ECA's category path parser", but no csproj references it ([`package-registry.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L58) says so too).
  - `:67`: the social media projects are "packable" (they are not).
  - `:39`: "Source categories: the three layers" (see 09-19).
  - No rows for `delivery/Abstractions`, `to-extract/eca/packages/{Domain,Persistence,Registration,Testing}`, `to-extract/{be,countries,platforms,posts}`, `to-extract/ore/packages/Testing`, their 8 test tiers, or `B/tools/run-backend-tests.py`.
- [`architecture.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L36): `sources/{Abstractions,Aggregates,Olx,Validation}` -- three of the four are gone.
- `codebase.md`:
  - `:7`: the slnx "groups Packages/, Sources/, Services/ and Tests/", but its folders are `/Packages/{Collection,Delivery,Registries,Scfd}`, `/Services/{Scfd,RealEstate}`, `/ToExtract/*` and `/Tools/`.
  - `:10`: lists the concept `Containers` (removed by 042; no such folder).
  - `:29-31`: ECA "`Abstractions`, `Aggregates` and `Validation`" -- no Validation exists; it omits Domain, Persistence, Registration, Testing and SocialMedia, and the tiers `Eca.{Abstractions,Registration,Testing}.Tests.Unit`.
  - `:32-34`: omits `to-extract/be/packages/Testing` and `Be.Testing.Enums.Tests.Unit`.
  - `:43`: names 6 of the 11 host verbs; `pipelines`, `sources`, `subscriptions`, `processing` and `assets` are missing (`B/service/Scfd.Api/*/…Verb.cs` `Name`).
- [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L64-L65) lists the Docker tiers but omits `ScfdAdapters.Tests.Integration`, which also uses Testcontainers through `tests/Shared`.
- Fix: after 09-D3, correct these lines and point each at package-registry.md.

### 09-13 (medium) -- package-registry.md and sources-family.md contradict the MSBuild guard and the csproj graph
- Layer: `engineering/architecture/package-registry.md`, `engineering/development/sources-family.md`, `engineering/development/development.md`.
- `package-registry.md`:
  - `:17` gives Eca.Abstractions' references as "Eca.Domain, the kernel and Files.Abstractions". The csproj also references `Platforms.Abstractions.ToExtract`, `Omd.Abstractions.ToExtract` and `Abstractions.ToExtract`.
  - `:26` and `:37-42`: SocialMedia.Abstractions "holds the post source type and read method", with Eca.Abstractions as a consumer. It holds no type, and [`Directory.Build.targets`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L61-L62) forbids ECA from referencing it.
  - `:27`: the fe peer is `>=0.0.81`; it is `>=0.0.97` ([`fe-scfd/package.json`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/packages/fe-scfd/package.json#L45)).
  - `:96`: says Directory.Build.props packs "the `to-extract/{target}/packages` projects", against its own `:29` and [`Directory.Build.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L102-L104).
  - `:133-135`: pins `11.0.23-beta` / Files `11.0.0` / AI `11.0.0`; [`Directory.Packages.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Packages.props#L11-L14) has `11.0.45-beta` / `11.0.4-beta` / `11.0.6-beta`.
  - No rows for `Eca.Persistence.ToExtract` or `Eca.Registration.ToExtract`, though Scfd.Module references both.
- `sources-family.md`:
  - The title and `:13-15` still speak of a "Sources" family; it is now ECA.
  - `:24`: lists references to SocialMedia and Ore.Urls (wrong) and misses Eca.Domain, Platforms and Abstractions.ToExtract. It also says the package holds "family and posture vocabularies", which do not exist ([`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L38) itself says there is no family or posture).
  - `:25`: says Aggregates has "no repository or validator yet"; three repository interfaces and the Content{Source,SourceCategory} entities exist.
  - `:91` and `:121`: the rules allow the social media reference, which the guard forbids.
  - `:109`: names "the social media and validation packages".
  - `:156`: says to-extract projects are packed. `:160`: says Eca ids are created "by its first push".
- [`development.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/development.md#L10) still says "registry-neutral `WoD.Sdk.Beta.Be.Scfd.Sources.*` packages".
- Fix: correct the rows from the csproj graph, and rename the doc to the ECA family (e.g. `eca-family.md`), updating the links.

### 09-14 (medium) -- contract.md's engine seams and declaration gates describe the pre-split code
- Layer: `engineering/architecture/contract.md`, `engineering/architecture/architecture.md`.
- [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L5): "Everything in `packages/Abstractions`". In the table at [L128-L143](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L128-L143), `IFetchClientFactory`, `IFetchTransportFactory`, `IChallengeDetector`, `IBrowserRenderer` and `ICaptureReader` (with `Capture`, `FetchOutcomeType`, `LinkObservation`) sit in "`Capabilities.Fetching` / `Capabilities.Challenges` / `Capabilities.Rendering` / `Readers`". They live in `B/sources/Collection.Abstractions/{Fetching,Challenges,Rendering,Readers}`, namespaces `WoD.Sdk.Beta.Be.Scfd.Collection.*`.
- [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L136): the fetch client is "inline in `Module/Capabilities/`". It is `B/sources/Collection/Fetching/SourceFetchClientFactory.cs`. [`architecture.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L52) says `sources/Collection`, so the two docs disagree.
- [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L192-L194): named-source brokers "live in a private repository, one package per source". They were merged in 2026-11-12 and are image-only.
- [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L42-L49):
  - The gates run in `RegistrationRules.ValidateDeclaredContentSource`, and "a provisioner's setup fails on the first breach". That method is gone.
  - At run time only `publisher-naming` remains ([`RegistrationRules.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationRules.cs#L23) · [L69](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationRules.cs#L69)).
  - `robots-ignore` and `capability-policy` moved to package-test checks ([`ContentSourceRegistrationChecks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Testing/Registration/ContentSourceRegistrationChecks.cs#L17-L20)), as [`registration.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/registration.md#L13-L18) · [L36-L38](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/registration.md#L36-L38) says. [`registration.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/registration.md#L9) still says that a breach fails setup.
- [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L38): `ContentSourceModel` carries `type`; the property is `PlatformInstanceType` ([`ContentSourceModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceModel.cs#L17)).
- Fix: rewrite the seam table with the Collection namespaces and folders, delete `:192-194`, and replace `:42-49` with registration.md's rule.

### 09-15 (medium) -- The removed permission model is still documented
- Layer: `README.md`, `architecture.md`, `contract.md`, `source-catalog.md`, `backlog.md`.
- Migration 088 dropped source, host and policy permission, `pending_approval` and the `permission` pause reason ([`088-entity-updates/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/088-entity-updates/Apply.sql#L9-L12) · [L88](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/088-entity-updates/Apply.sql#L88)). `PipelineStatus` has no `PendingApproval` and `PipelinePauseReasonType` has no permission.
- Still documented in:
  - [`README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/README.md#L86) ("robots, permission, pacing ... policies").
  - [`architecture.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/architecture.md#L54) ("Permission, pacing, robots ...").
  - [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L24) (`pendingApproval`, "denied source"), [L30](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L30) (`permission` open), [L56](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L56), [L137](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L137) ("after permission/pause gates"), [L181](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L181), [L605](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L605) (overview fields `state`, `contentSourceState`, `permission`; actual `status` and `contentSourceStatus`, no permission, [`ContentSourceOverviewModel.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Sources/ContentSourceOverviewModel.cs#L37-L40)), `:613`, `:620`, `:880`, and `:985` (`ownFetch`, `pendingApproval` -- neither exists).
  - [`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L150-L151) · [L157-L158](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L157-L158) (`Permission.Restricted`).
  - The backlog row `S32 Let an operator grant a restricted source` ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L369)), which contradicts [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L48).
  - The ORE row "host permission strings" ([`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L384)).
- Fix: delete each mention and the S32 row.

### 09-16 (medium) -- Containers (dropped by 042 on 2026-12-03) are still documented
- Layer: docs.
- Where: [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L10), [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L263) · [L399](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L399), [`development/subjects.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L110) · [L112](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subjects.md#L112), [`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L54) · [L57](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L57) (the "`ocharo-events` container", the "profile's private container"), [`ai-operations.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/ai-operations.md#L96) and [`subscription-selectors.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subscription-selectors.md#L82) · [L84](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/subscription-selectors.md#L84).
- [`042-drop-containers/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/042-drop-containers/Apply.sql#L5): "SCFD's data is one shared pool".
- The code's own XML docs keep the word too ([`IPostBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Posts/IPostBroker.cs#L16) · [L18](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Posts/IPostBroker.cs#L18), [`SubscriptionSelector.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/SubscriptionSelector.cs#L32) · [L49](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Delivery/SubscriptionSelector.cs#L49), [`IScfdReadBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/Reads/IScfdReadBroker.cs#L10)). They belong to the code areas, but the same sweep should fix them.
- Fix: say "the pool" or "the subscription's scope".

### 09-17 (medium) -- ai-operations.md documents a `--source` selector the verb does not take
- Layer: `engineering/development/ai-operations.md`.
- Where: [`ai-operations.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/ai-operations.md#L41-L52) document `sources processing --list --source <id|family/handle>`, ambiguity across "families", and `--list` printing `<id> <family/handle> <mode>`.
- The verb's usage is `--source <id|key>` ([`ContentSourcesVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Sources/ContentSourcesVerb.cs#L20)). Sources have no family or handle ([`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L38)).
- Reproduction: `dotnet Scfd.Api.dll sources processing --list --source site/www.afisha.uz` is refused as an unknown source, so an operator following the doc fails.
- Fix: document `<id|key>` (e.g. `afisha_uz_website`) and the real output columns.

### 09-18 (medium) -- The content-source rename left no current definition, and old names elsewhere
- Layer: `product/glossary.md`, `engineering/development/source-catalog.md`, `real-world-model.md`, `package-registry.md`, `backlog.md`.
- `product/glossary.md` (last updated 2026-11-30) defines only the stages. "Content source" and "content publisher" (090, 2026-12-14) are defined nowhere.
- [`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L72-L74) still defines "**post publisher**" and "**post source**". [L99](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L99) keeps the heading "Post source declaration and storage", which breaks the anchor in [`Sources/sources.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/sources.md#L5) (`#content-source-declaration-and-storage`).
- [`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L110) · [L123](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L123) · [L133-L136](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L133-L136) · [L157-L161](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L157-L161) describe the field `Type` with `Web`; the spec has `PlatformInstanceType` with `Other` ([`ContentSourceSpec.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentSources/Models/ContentSourceSpec.cs#L21), `B/to-extract/platforms/packages/Abstractions/Enums/PlatformInstanceType.cs`). `:116-117` cites `PostSourceTypeConstants`, which no longer exists.
- [`real-world-model.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L56) maps `PostSourceType` through `PostSourceTypeMapping`; both are gone, and `ContentSourceModel` uses `PlatformInstanceType`. [L115](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L115) keeps "Retire `PostSourceType`" open, though it is done.
- Old "post source" wording remains at [`package-registry.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L26) · [L33](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L33) · [L39](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L39), [`sources-family.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/sources-family.md#L24) · [L75](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/sources-family.md#L75) · [L91](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/sources-family.md#L91) and [`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L390).
- [`glossary.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/glossary.md#L28) says "'harvest' names neither the service nor a stage", while [`deploy.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L5) · [L13](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L13) set `product`/`service: harvest`. [`brand.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/brand/brand.md#L16) already documents `harvest` as the deployment ID until the cut-over.
- Fix:
  - Add a Sources section to the glossary (content publisher, content source, content source category, catalog entry, on/off) and narrow line 28 to "service and stage names".
  - Rename the source-catalog heading and terms, and tick or delete the real-world-model point.

### 09-19 (low) -- "Three category layers" against the two-layer rule
- [`development.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/development.md#L7) ("the three category layers, `{Registry}ExternalCategories`, `{Registry}InternalCategories` and `ScfdCategories`") and [`file-references.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.claude/rules/file-references.md#L39) ("the three layers") contradict [`source-categories.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L10-L13) · [L30](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L30) ("Two layers per content source", "must not keep an SCFD-wide category tree").
- No `ScfdCategories` exists in code. The code's names are `{Registry}{External,Internal}CategoryType` (`B/sources/Olx/OlxExternalCategoryType.cs`), while [`source-categories.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L12) · [L14](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L14) names the pattern `{Registry}ExternalCategory`.
- Fix: say "two layers" and use the `…CategoryType` names.

### 09-20 (medium) -- product/context.md: stale current state, and a decision log that stops on 2026-12-08
- Layer: `product/context.md`.
- `:7` "v0.2 is in progress". v0.2 completed on 2026-12-03 and v0.4 is in progress ([`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L5)).
- `:9-20` describe every Ocharo reader capturing on dev, and harvest-prod serving "OLX and the other marketplace sites". Since 2026-12-09 the host registers only Afisha's and OLX's websites ([`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L18-L21), [`package-registry.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/package-registry.md#L104-L106)). [`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L357) (S18 note "ANONS, Uzexpocentre and CAEx run on dev on schedule") is stale the same way.
- § Decisions lacks the binding decisions CLAUDE.md and the docs cite: 2026-12-09 two registered sources; 2026-12-11 publishing paused; 2026-12-12 ECA and OMD names "for now"; 2026-12-14 content-source rename and the on/off source rule.
- Dated entries keep removed names: `:44` `fe-harvest/admin`, `:77` `post_sources` (renamed by 090).
- Fix: rewrite Current state for v0.4, append the missing decisions, and bump the date.

### 09-21 (low) -- decisions.md contradicts the schema doc on object names
- [`decisions.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/decisions/decisions.md#L26-L27) says "constraint and index names and the migrator's history keep the prefix".
- [`migrations.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/migrations.md#L55-L58) and [`contract.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/contract.md#L217-L221) say 033 removed the prefix (`pk_harvest_runs` -> `pk_runs`) and the history is `scfd_migration_history` ([`ScfdModuleConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdModuleConstants.cs#L6)).
- Fix: correct the sentence.

### 09-22 (low) -- Stale "today" and "until" passages after the startup sync shipped (0a54f501)
- [`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L197-L205): "Today, both provisioners create missing publishers ...", "Startup sync will check ownership", "`Sources.Abstractions` owns ... `Sources.Validation` supplies ...".
- [`source-catalog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-catalog.md#L222-L226): "Today the field is nullable and the publisher insert omits it". `ContentPublisherEntity.LogoFileId` is `required Guid` ([`ContentPublisherEntity.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentPublishers/Entities/ContentPublisherEntity.cs#L24)) and 085 made the column NOT NULL.
- [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L155-L157) and [`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L405): conformance skips last "until the startup registry sync is designed". The sync exists; the remaining gap is that test-declared sources cannot reach a running image.
- Fix: rewrite these passages to the shipped state.

### 09-23 (low) -- real-world-model.md: points done but not ticked
- [`real-world-model.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L128) keeps "SCFD's own WoD rename and re-pin to `WoD.Sdk.Beta.Be` `11.0.11-beta`" open. The ids are `WoD.*`, and the pin is `11.0.45-beta`.
- `:115` is open but done (see 09-18).
- Fix: tick both.

### 09-24 (low) -- Dead anchors
- [`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L420) links `#v04--carried-from-v02`, which no backlog heading matches.
- [`Sources/sources.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/sources.md#L5) links `source-catalog.md#content-source-declaration-and-storage` (see 09-18).
- These are the only two dead anchors outside research. There are no dead relative links.
- Fix: retarget the links (09-M1 keeps them from recurring).

### 09-25 (low) -- v0.4's "Confirmed files" freeze names four paths that do not exist
- [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L15) · [L19](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L19) · [L20](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L20) · [L21](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L21) name:
  - `B/to-extract/eca/packages/Validation/.../ContentPublisherSpecValidator.cs` (gone).
  - `.../Validation/Extensions/KeyValidationExtensions.cs` (now `B/to-extract/eca/packages/Persistence/Validators/KeyValidationExtensions.cs`).
  - `B/to-extract/validation/packages/Formats/{Text,Url}ValidationExtensions.cs` (gone).
- This is the frozen-file table, not an iteration list, so a dead row freezes nothing.
- Fix: the developer re-confirms the moved file, and the three dead rows are dropped.

### 09-26 (low) -- product/product.json is retired but still referenced, and its description differs from deploy.yml
- `repo-structure.md:71-73` and `conventions/design/identity/product-manifest.md` say product.json is retired once `deploy.yml` carries the identity, and that Wheelhouse ignores the file from then on.
- [`deploy.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/deploy.yml#L5-L7) carries name and description ("... for connected products, with its own source readers."). [`product.json`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/product.json#L5) holds a different description.
- [`file-references.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.claude/rules/file-references.md#L10) still says it is "read by consoles".
- Fix: delete `product/product.json` and the row.

### 09-27 (low) -- Docs nobody links to, and leads that do not index their folder
- `engineering/architecture/blockers/blockers.md` is linked only from `v0.4.md`. Neither `architecture.md` (whose only index entry is real-world-model) nor [`engineering.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/engineering.md#L7-L18) nor `file-references.md` lists it.
- `engineering/engineering.md` does not list `engineering/sources.md`.
- Fix: index both in their lead docs and add file-references rows.

### 09-28 (low) -- The product stage is not recorded in the repo
- [`backlog.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/backlog.md#L208-L211) (Iteration 56, "Define SCFD's product stages") is open. The hub `catalog.yml:311` already records `stage: Prototype` and prints it on every prompt.
- The hub's `status: "In progress: v0.2 ..."` (`catalog.yml:312`) is also stale. That is a hub file, outside R.
- Fix: record the stage in `product/context.md` and close or reword Iteration 56; correct the hub status in a hub pass.

---

## Missing tests

### 09-M1 (low) -- No docs check
- Tier: the Release scripts job.
- Nothing fails on a dead relative link, a dead anchor (09-24) or a backticked repo path that no longer exists (09-12, 09-25). A small Python check over `*.md` outside `engineering/research/` would have caught 09-24 and the dead paths in 09-12.

### 09-M2 (low) -- No test on the documented PostgreSQL floor
- Tier: the Migrations tier.
- Every database tier runs `postgres:18-alpine` ([`PostgresServer.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Shared/PostgresServer.cs#L11)), so a migration that needs a newer server than the docs promise passes (09-2). Once 09-2 settles the floor, add a migration-set case on that floor's image, or the boot self-test case that refuses an older server.

---

## False positives

- **The runtime declaration path accepts `RobotsPolicyType.Ignore`** ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L232), `ContentSourceSettingsValidator` only checks `IsInEnum`). This is intended:
  - [`registration.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/registration.md#L13-L18) · [L36-L38](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/registration.md#L36-L38) moved spec rules to package tests (`ContentSourceRegistrationChecks.DeclarationsValid`, run over every registry by `B/tests/ScfdAdapters.Tests.Unit/DeclaredContentSourceGateTests.cs`).
  - Only code declares sources, and the package sync hard-codes `Obey` ([`ScfdContentPackageSyncHook.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs#L60)).
  - Only the contract.md text is stale (09-14).
- **"Eight conformance suites, ScfdRead without a fake"** ([`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L32-L34)) is accurate: 8 `*ConformanceTests.cs` in `B/tests/Scfd.Tests.Conformance`, and only `ScfdReadConformanceTests` has no Fake class.
- **`B/sources/{Abstractions,Aggregates,Domain,Testing,Validation}`** exist on disk, but they hold untracked `obj/`, `bin/` or `.idea` only and are not in git or the slnx. Only the docs that name them are wrong (09-12).
- **Post merges still exist** (`IPostBroker.MergeAsync`, `api/post-merges`) although [`context.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/context.md#L83) decides "merging happens only on subjects". That is a decided, not-yet-built direction, not drift of state.
- **`Scfd:Processing:Extraction:Wanted` and selector demand still exist** although [`decisions.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/decisions/decisions.md#L17-L22) says AI is an operator switch. The entry is marked "decided, not built", and the backlog carries the work.
- **`render-html.sh`** (cited bare in [`blockers.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/blockers/blockers.md#L11) and [`real-world-model.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/architecture/real-world-model/real-world-model.md#L10)) is not in R or the hub. It is the workspace script `system/conventions/scripts/render-html.sh`, which is intended.
- **Brand hashes**: all 7 SHA-256 values in [`brand/brand.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/product/brand/brand.md#L66-L82) match the files.

---

## Checked, nothing found

- **README run and test commands:**
  - Compose port 8397 ([`docker-compose.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/docker-compose.yml#L33), [`.env.example`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/deployment/.env.example#L7)); https 8400 / http 8401 and `LOCAL_SETTINGS` ([`launchSettings.json`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Properties/launchSettings.json#L8) · [L11](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Properties/launchSettings.json#L11)).
  - `tools/tests` exists; the pnpm scripts `lint` / `test` / `build` / `check:package` / `dev:demo` / `dev:http` exist.
  - Every `AddScfd*` extension and `MigrateScfdOnStartupAsync` sits in the namespaces README names; `IScfdReadBroker` has `GetAllContentSources` and `GetPostById`, and `IRealEstateSearchBroker` exists.
- **Contract member lists** of `IRegistrationBroker`, `IRunBroker`, `IPostBroker` and `IDeliveryBroker` match the interfaces.
- **composition.md:** the admin panel list matches `F/packages/fe-scfd/src/admin/index.ts`; `scfd-console.json` / `scfd.console.v1` is emitted by [`web/vite.config.ts`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.frontend-services/apps/web/vite.config.ts#L61-L67).
- **`product/flows/flows.md`:** the routes `api/ocharo/content-sources/{registry,setup}` and `api/subscriptions/{id}/events` exist.
- **Host verb usage:** the docs for `processing`, `subjects`, `subscriptions`, `extract`, `post-tags` and `assets` match each verb's Usage string (the only mismatch is `sources`, 09-17). `ocharo` and `marketplace` were not compared: their usage text is built differently.
- **codebase.md § Tests:** all 14 named test classes and the `tests/Shared` helpers exist, and `PostDeliveryCollection` and `ImageRunSkipException` are where it says.
- **frontend-guidelines.md:** 179 backticked identifiers all resolve, and the console routes match `F/apps/web/src/bootstrap/router/Routes.ts`.
- **Hub paths the repo cites** (ideas, docs, conventions, `scripts/release`, the events-integration tasks files) all exist.
- **Lead docs** (repo-structure § Documents):
  - Every `product/` and `engineering/` folder has its `{folder}.md`, except `planning/` (exempt), `brand/icons` and `brand/review` (asset folders documented in brand.md) and `features/` (09-D5).
  - Every `packages/Module` lane has a lead doc except `ApiKeys/` and `Store/`, which `Persistence/persistence.md` names, as [`codebase.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/codebase.md#L24) says.
  - Every `sources/{Source}` reader and every `to-extract/{target}` has its lead doc; package folders carry a README beside the csproj (allowed).
- **Version-track iteration lists and `engineering/research/*` content:** skipped per brief.
