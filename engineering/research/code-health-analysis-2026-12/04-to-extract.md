# 04 to-extract -- ECA registration, contracts, test kit, OMD, ORE, social media, extraction readiness

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `0401a774`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

`0401a774` is `1d54f2fd` plus one test-only commit. Nothing was built or run. Cited prior findings: the
repository-layer reviews [A](repository-layer-a-aggregates.md), [B](repository-layer-b-write-safety.md),
[C](repository-layer-c-routes.md) and [D](repository-layer-d-tests-core.md).
The working tree had another chat's uncommitted edits to `CLAUDE.md`, `source-catalog.md` and
`sources-family.md` during the review; the drift below is against the files as read.

## Summary

- Health: the ECA contracts and test kit are small, well-guarded and well-tested. The registration sync (0a54f501) is a
  clean plan/apply design. Its failure paths are the weak side: a store conflict escapes as an exception, failures are
  ignored by the verbs, and the coordinator has no test.
- Top risk 1 (04-1): a declared source whose address another key already holds makes the sync throw. The host does not
  start, and the conflict is not reported. Migration 089's key map is the only thing keeping today's lanes safe.
- Top risk 2 (04-2): the new `Eca.Registration.Tests.Unit` tier is built but run by no CI gate.
- Top risk 3 (04-D1, extends C-C1): `IsRegistered` has no runtime reader. Retiring stops nothing, so a source dropped
  from every package keeps collecting. C-C1's damage is limited to the publisher's wire flag.
- Extraction: ECA cannot move to its own repo until four other to-extract targets ship. Meanwhile every packable SCFD
  package depends on an unpacked `.ToExtract` project, against domain-structure.md, so no SCFD package can publish (04-D2).

## Confirmed defects

### 04-1 (medium) A declared source whose address another stored key holds crashes the sync instead of becoming a conflict
- Status: open at HEAD `0401a774`.
- layer: `Eca.Registration` (ContentSourceSyncService)
- where: [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L35-L43) adds every
  spec whose key is not stored. It never checks the address.
  - `:73` inserts the additions before the retirements.
  - `ux_content_sources_address UNIQUE (platform_instance_type, url)` is immediate and covers retired rows too
    ([`089-content-sources/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L44)).
  - The insert's 23505 leaves `CreateRangeAsync` as a `DbUpdateException` (repository side: B-D1).
  - Nothing catches it in `ContentPackageSyncService.SyncAsync`, in
    [`ScfdContentPackageSyncStartupExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncStartupExtensions.cs#L20), or in
    [`Configurations/HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L48).
- reproduction: a store holds `content_sources(key='afisha_fashion', url='https://www.afisha.uz/')`, written by Ocharo setup
  before the Afisha package existed. Alternatively, a package renames its source key (`olx_uz_website` to `olx_uz_site`).
  Boot: the plan has `Added=[afisha_website]`, the INSERT raises 23505 and the unit rolls back. `ConfigureAsync` then
  throws and Scfd.Api does not start. The `ocharo` and `marketplace` verbs crash the same way.
- context: 089 renames exactly these legacy keys ([`089-content-sources/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L13) · [L133-L135](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L133-L135): `afisha_fashion` and
  `afisha_exhibitions_ru` become `afisha_website`, "a taken key is skipped"). The risk is known, but only that data map
  covers it. The planned port of Ocharo channels into C# packages ([`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L123) · [L553](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L553)) hits the same insert unless every
  package keeps the provisioner-derived key `{publisher}_{channel}`.
- fix: in `PlanAsync`, index the stored rows by `(PlatformInstanceType, Url.AbsoluteUri)`, also across the declared set.
  Report an `AddressHeld(key, heldBy)` conflict for an add whose address another key holds, and write nothing for it,
  the way `ModuleRegistrationBroker.IsAddressTakenAsync` does. Publishers need the same shape for the case-insensitive
  name (A-C2).

### 04-2 (medium) CI never runs the ECA registration unit tier
- Status: open at HEAD `0401a774`; the lead doc merges it with 07-1 and 09-1.
- layer: `.github/workflows`
- where: [`publish-docker-image.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-docker-image.yml#L48) and [`publish-packages.yml`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.github/workflows/publish-packages.yml#L121). Both list
  every to-extract tier (`Eca.Tests.Unit`, `Eca.Abstractions.Tests.Unit`, `Eca.Testing.Tests.Unit`, `Eca.Tests.Architecture`,
  …) except `to-extract/eca/tests/Eca.Registration.Tests.Unit`. `tools/run-backend-tests.py --solution` builds the
  whole solution but runs only the listed projects.
- reproduction: break `ContentPublisherSyncService.PlanAsync` (for example, drop the `Restored` branch) and push. Both
  gates stay green. Only `Scfd.Tests.Integration`'s two-package happy paths would catch some of it.
- fix: add the tier to both lists. Better, have the gate discover `**/*.Tests.Unit` and `**/*.Tests.Architecture`
  instead of keeping a hand list.

### 04-3 (low) The `status` verbs write, and every verb ignores a failed sync
- Status: open at HEAD `0401a774`.
- layer: `service/Scfd.Api` (OcharoSetupVerb, MarketplaceSetupVerb)
- where: the sync runs before the verb branches:
  - [`OcharoSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs#L36), with the `status` branch at [L37](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs#L37);
  - [`MarketplaceSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Marketplace/MarketplaceSetupVerb.cs#L37), with `status` at [L53](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Marketplace/MarketplaceSetupVerb.cs#L53).

  Both discard the `Result`, even though their own comment says the setup "reads the synced publishers and sources".
- reproduction:
  1. On a store with Ocharo channels, run `ocharo status`. It commits `is_registered=false` and a new `updated_at` for
     every provisioner row (C-C1) before it prints.
  2. With Files unreachable, run `marketplace setup --profile olx`. `UploadLogosAsync` fails and the sync rolls back
     (logged only), yet the setup continues against an unsynced store.
- fix: make status read-only (no sync). Have setup stop with exit 1 and the sync's error when the sync fails.

### 04-4 (low) The sync and the provisioners leave registered sources under retired publishers
- Status: open at HEAD `0401a774`.
- layer: `Eca.Registration`, plus the provisioners in `sources/Module`
- where:
  - [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L23) resolves publishers from every stored row, retired ones included.
  - [`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L82) retires a publisher that no package declares, even when a declared source names it.
  - The broker's redeclare restores the source alone ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L287)).
  - Both provisioners redeclare a source on a mode change ([`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L153-L157),
    [`MarketplaceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L234-L238)). They declare a publisher only when the source is
    missing ([L131-L145](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L131-L145), [L212-L224](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L212-L224)).
- reproduction:
  - (a) Boot, which retires Ocharo publisher P and its channels (C-C1). Then run `ocharo setup --publisher P`, asking for
    another model-processing mode. Each channel ends `is_registered=true` while P stays `false`. The next boot retires
    the channels again.
  - (b) A host registers package B, whose source names publisher `alpha` from package A, without A. The sync retires
    `alpha` and keeps B's source registered under it.
- fix: the sync treats a publisher named by any declared source as declared. Under package ownership, it fails the plan
  with `PublisherNotDeclared` instead. Drop the redeclare's `IsRegistered = true`, since registration belongs to the
  sync; this is the open [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L649).

### 04-5 (low) `ContentPackageChecks.Valid` passes category bindings the host refuses at boot
- Status: open at HEAD `0401a774`.
- layer: `Eca.Testing` (ContentPackageChecks)
- where: [`ContentPackageChecks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Testing/ContentPackages/ContentPackageChecks.cs#L73-L79) (`KeysUnique` has no binding
  rule) and [L112-L120](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Testing/ContentPackages/ContentPackageChecks.cs#L112-L120) (`CategoryBindingsResolve` checks only that the source exists).
  - SCFD's model build throws when one source key holds two enums or one enum sits under two keys
    ([`ScfdModelContributions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdModelContributions.cs#L15-L29)).
  - ECA's own sync silently keeps the first binding per key ([`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L21-L22)).
- reproduction: package A binds `Of<OlxExternalCategoryType>(olx_uz_website)` and package B binds
  `Of<SampleType>(olx_uz_website)`. `ContentPackageChecks.Valid([A, B])` returns `[]`. Scfd.Api then throws
  `InvalidOperationException` ("composed with two enums") on the first `ScfdDbContext` use. A non-SCFD ECA host would
  instead sync whichever package registered first.
- fix: add `CategoryBindingsUnique` (one binding per source key, one source per enum) to `Valid`. Testing README
  `:75-83` says the package tests run exactly this set.

### 04-6 (low) `LogoChecks` lets script through, although it claims "runs no script"
- Status: open at HEAD `0401a774`.
- layer: `Eca.Testing` (Logos)
- where: [`LogoChecks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Testing/Logos/LogoChecks.cs#L37-L40) rejects only `<script>` elements and `on*`
  attributes.
- reproduction: `FailureOf` returns null for each of these:
  - `<svg xmlns="http://www.w3.org/2000/svg"><a href="javascript:alert(1)"><rect width="1" height="1"/></a></svg>`
  - `<set attributeName="onclick" to="alert(1)"/>` and `<animate attributeName="href" values="javascript:…"/>`
  - `<foreignObject>` holding HTML
- impact: the logos are uploaded with `FileVisibility.Public` ([`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L39)). The inputs are
  embedded, developer-authored resources, so this is low.
- fix: allow-list the elements and attributes, or reject any `javascript:` or `data:` reference, `set` and `animate`
  aimed at `on*` or `href`, and `foreignObject`. Move the rule to the Files test kit as already planned
  (README `:26`, [`ContentPublisherSpecChecks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Testing/ContentPublishers/ContentPublisherSpecChecks.cs#L45)).

## Plausible

### 04-P1 (medium) A lane or production store holds a package address under a key 089 did not map
- Status: unchanged at HEAD `0401a774`; the query still settles it.
- 04-1 fires at the first boot of a 0a54f501+ build when a store holds `https://www.olx.uz/` or `https://www.afisha.uz/`
  (`other`) under a key other than `olx_uz_website` or `afisha_website`. 089 maps only `olx_website`, `afisha_fashion` and
  `afisha_exhibitions_ru`, and skips a taken key.
- run: on haven, ocharo and prod run
  `SELECT key, url FROM scfd.content_sources WHERE platform_instance_type='other' AND url IN ('https://www.olx.uz/','https://www.afisha.uz/') AND key NOT IN ('olx_uz_website','afisha_website');`.
  Any row means that host fails to start.

### 04-P2 (low) A broken external enum fails the sync with a `TargetInvocationException`
- [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L35) dispatches through `MethodInfo.Invoke` without `BindingFlags.DoNotWrapExceptions`.
- A kernel reader's refusal (an `[EnumRoute]` with a null route, Testing README `:17-18`) or a duplicate stored member
  (`ToDictionary`, `:57`) reaches the host log as the reflection wrapper, so the cause is hidden.
- run: bind an enum with `[EnumRoute(null!)]` in a test host, boot it and read the exception type.
- fix: see 04-D10.

## Design improvements

### 04-D1 (medium, extends C-C1) Retirement is state nothing reads, so it stops nothing
- where: `IsRegistered` on sources has no reader in B or F outside the sync, the repositories and the test-only broker
  path. On publishers it is only mapped to the wire ([`RegistrationMapper.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationMapper.cs#L76)), and the
  console reads it nowhere (`fe-scfd` declares it in contracts only).
- effect:
  - C-C1's harm is today limited to the publisher's `isRegistered` field and the `updated_at` churn.
  - The intended behaviour is missing: a source dropped from every package keeps its Active settings and pipelines, and
    is collected forever. [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L551-L553) ("Mark missing declarations and stop their collection while keeping historical
    posts readable") and [L182-L183](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L182-L183) describe this behaviour.
- fix: once the C-C1 origin rule lands, the scheduler, catalog and sections reconcile read the source's registration, so
  an unregistered source runs no pipeline. Add an E2E case: drop a package, boot, and expect no run of its pipelines.

### 04-D2 (high, extraction blocker) Packable SCFD packages depend on unpacked `.ToExtract` projects
- where: [`WoD.Sdk.Beta.Be.Scfd.Abstractions.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Abstractions/WoD.Sdk.Beta.Be.Scfd.Abstractions.csproj#L18), `B/packages/Module/*.csproj:21-25`,
  `B/packages/Testing/*.csproj:17`, `B/sources/Collection.Abstractions/*.csproj:13` and `B/sources/Olx/*.csproj:18`. These
  are 16 project references from SCFD into `to-extract/eca`.
- rule: `conventions/development/repo/structure/domain-structure.md:243-245` says "a packed package never depends on one".
  [`verify-release-packages.sh`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/scripts/verify-release-packages.sh#L62-L65) rejects such a nuspec, and [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L366) records that no `be-v*`
  tag has published since.
- the chain ECA waits on: none of these upstream targets is packed.
  - core kernel and test-kit pieces: `to-extract/be/packages/{Abstractions,Testing}`
  - OMD: `to-extract/omd`
  - ORE.Testing: `to-extract/ore/packages/Testing`
  - Platforms: `to-extract/platforms`
  - the Platforms and `Eca.Domain` cycle (A-D5) forces an interleaved release.
- fix (final shape):
  1. Release order: core pieces into `WoD.Sdk.Beta.Be.Abstractions` and `.Testing`, then OMD, then ORE, then Platforms
     (resolve A-D5 first: move `ContentSourceReadMethod` into Platforms or the read-method map into ECA), then ECA.
  2. Then swap the 16 project references for package references.
  3. Until then, keep publishing paused rather than packing a to-extract project.

### 04-D3 (medium) What still ties ECA to SCFD (the extraction readiness inventory)
- 04-D2 above, plus the items owned by earlier reviews: SCFD holds the ECA DDL, the native enum mapping and the closed
  category mapping (A-D2); Persistence's tests and conformance live in `Scfd.Tests.Integration` (D-T1, D-D1).
- build guards: the ECA layer rules exist only in SCFD's [`Directory.Build.targets`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L47-L89) · [L232-L241](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L232-L241). Every ECA project
  also loads SCFD's `tools/InterfaceDocumentation` analyzer through [`Directory.Build.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L136-L139). ECA needs its own
  `Directory.Build.*` carrying these rules.
- docs: ECA code and docs point into SCFD docs, which then dangle:
  - [`ContentSourceCategoryConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentSourceCategories/Constants/ContentSourceCategoryConstants.cs#L4) and Abstractions README `:45` point to `engineering/development/source-categories.md`;
  - eca.md `:26` points to `sources-family.md`.

  The category model doc belongs in ECA.
- registration:
  - Its only end-to-end test is SCFD's `ContentPackageSyncTests`.
  - Its required serialization (the `OnBegunAsync` lock) is implemented only by SCFD's hook (C-D4).
  - Its unit tier is outside CI (04-2).
- tests in the wrong repo: `Eca.Tests.Unit` tests Platforms (04-D4). `Eca.Testing` holds OMD's and Files' rules (04-D5).
- fix: each item above, in its own task. eca.md should list them as the extraction checklist.

### 04-D4 (low) `Eca.Tests.Unit` tests Platforms, not ECA
- where: its only file is `B/to-extract/eca/tests/Eca.Tests.Unit/Platforms/PlatformAddressShapesTests.cs`, which tests
  `PlatformAddressShapes`. The csproj references Aggregates and SocialMedia, and neither is used.
- fix: move the file to `to-extract/platforms/tests/Platforms.Tests.Unit` and delete `Eca.Tests.Unit`, or fill it with
  ECA tests (04-MT).

### 04-D5 (low) OMD has no test kit and no tests; its spec rules live in ECA's kit
- where: `B/to-extract/eca/packages/Testing/{Organizations,Brands}` (`BrandSpecChecks`, `OrganizationSpecChecks`) and
  `Logos` (the Files rule). README `:25-26` acknowledges this. `to-extract/omd` has no `tests/` folder.
- fix: create `Omd.Testing.ToExtract` and `Omd.Tests.Unit`, and allow `Omd.Testing` in `CheckEcaIsolation`.
  Move the logo checks into the Files test kit.

### 04-D6 (low) The sync silently keeps the first duplicate declaration
- where: `DistinctBy(Key)` at [`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L18), [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L16) and
  [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L22).
- effect: two packages that declare one key with different values get whichever registered first. Only the test kit
  (`KeysUnique`) flags a duplicate, and only in tests that a host may not run on its own set.
- fix: the plan fails with `DeclaredTwice(key, …)` whenever two declarations of one key differ. Identical repeats stay allowed.

### 04-D7 (low) One Files hiccup skips the whole package sync
- where: [`ContentPackageSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPackages/Services/ContentPackageSyncService.cs#L20-L22) returns a failure before any vector when any logo upload fails.
  `HoldsAsync` ([`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L102-L104)) treats a failed `GetAsync` as "not held" and re-uploads.
- effect: a Files read or write error at boot leaves new sources, renames and categories unsynced until a later boot.
  The failure is only logged.
- fix: keep the stored `LogoFileId` when Files cannot be read. Report a failed upload as a per-publisher conflict and
  carry on with the vectors.

### 04-D8 (low) Registration takes the whole core umbrella for `IDataSession`
- where: `B/to-extract/eca/packages/Registration/*.csproj` references `WoD.Sdk.Beta.Be`, which brings ASP.NET Core and
  needs the OpenAPI generator stripped. It is allowed by [`Directory.Build.targets`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L85) and [`EcaSeparationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/tests/Eca.Tests.Architecture/EcaSeparationTests.cs#L117-L119).
- fix: the same as A-D6. Core ships a Data package holding `IDataSession`; Registration then takes it, Files.Abstractions
  and DI abstractions alone.

### 04-D9 (low) Guard gaps for the ECA family
- `Eca.Domain` is declared BCL-only (csproj comment, eca.md `:11`), but no target or architecture test enforces it.
  `CheckEcaIsolation` would accept any `Eca.*`, OMD or Platforms reference.
- `Eca.Testing` has no narrower target and no architecture test, because `Eca.Tests.Architecture` does not reference it.
- `RequireInheritdoc` ([`Directory.Build.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L127)) covers ECA Abstractions only, not Registration, Persistence or
  Testing, which implement interfaces. Their docs comply today, but nothing keeps them so.
- The `InternalsVisibleTo` rule ([`Directory.Build.targets`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L239), [`EcaSeparationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/tests/Eca.Tests.Architecture/EcaSeparationTests.cs#L40)) admits `Eca.Tests.*` only,
  while the family's own tiers are named `Eca.{Family}.Tests.Unit`.
- fix:
  - add a `CheckEcaDomainReferences` target (no project or package reference), a `Domain_ShouldReferenceTheRuntimeAlone`
    fact, and Testing to the architecture tier;
  - add the three folders to `RequireInheritdoc`;
  - widen the IVT prefix to `Eca.`.

### 04-D10 (low) `ContentSourceCategoryBinding` accepts any `Type`, and the sync dispatches by reflection
- where: [`ContentSourceCategoryBinding.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentPackages/Models/ContentSourceCategoryBinding.cs#L12) has
  `required Type ExternalCategoryType { get; init; }`, so the object initializer bypasses `Of<TExternal>()`.
  [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L18-L19) · [L35](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L35) uses `MakeGenericMethod` and `Invoke`.
- fix:
  - give the binding a private constructor, so `Of<TExternal>()` is the only way to build one;
  - have it carry a typed planner delegate captured in `Of<T>`, for example
    `Func<ContentSourceEntity, IReadOnlyList<ContentSourceCategoryEntity>, DateTimeOffset, ContentSourceCategorySyncPlan>`,
    so no reflection is needed and exceptions stay unwrapped (04-P2).

### 04-D11 (low) Dead and too-fine pieces
- `Ore.Urls` (`B/to-extract/ore/packages/Urls/UrlParts.cs`) has no consumer (ore.md `:11`) and no tests. Delete it
  (Prototype), or test it if it is kept. Its predicate also duplicates the URL rule D lists.
- Social media: 6 of the 8 per-network projects (Facebook, Threads, TikTok, WhatsApp, X, YouTube) and `InstagramPlatform`
  have no consumer. Each network project holds one alias of a `PlatformAddressShapes` host constant.
  - lego-grain § Floor applies: "a unit no consumer would take alone stays inside its owner".
  - Fold them until a consumer exists, keeping the 2026-12-11 one-project-per-network decision as the target layout.
  - Or record that the developer keeps them deliberately.
- `BrandSpec.Key` is a raw `string` with `BrandConstants.MaxKeyLength`/`KeyPattern`
  ([`BrandSpec.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/omd/packages/Abstractions/Brands/Models/BrandSpec.cs#L10)), while `OrganizationKey` and `ContentSourceKey`
  are typed `IStringKey`s. Add `BrandKey : IStringKey<BrandKey>` and `IBrand : IHasKey<BrandKey>`.

### 04-D12 (low) Two owners declare the OLX source
- where: `MarketplaceSite.Olx` ([`MarketplaceProfile.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProfile.cs#L70-L71)) carries its own copy of the
  OLX package's keys, name and description ([`OlxContentPackage.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/Declarations/OlxContentPackage.cs#L24-L52)). The provisioner's
  mode redeclare writes the marketplace copy's `Name` ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L285)).
- effect: the copies agree today. A renamed package source would flip names between boot and setup.
- fix: the marketplace profile references the package's source key and declares nothing ([`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L649)).

## Doc drift

- `04-DD1` `B/to-extract/eca/eca.md`:
  - The package table (`:9-16`) omits `Eca.Persistence` and `Eca.Registration`.
  - The Testing row (`:14`) omits ContentPackages, Organizations, Brands and Logos.
  - `:11,14-15,24` call Domain, Testing and SocialMedia "packable" and say ECA is "packed … on SCFD's `be-v*` line".
    Every to-extract project is `IsPackable=false` ([`Directory.Build.props`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.props#L102-L105), domain-structure.md:243).
  - `:16` says that only Instagram references Platforms; all 8 do.
  - `:18` misdescribes `Eca.Tests.Unit` (04-D4) and omits `Eca.Registration.Tests.Unit`.
- `04-DD2` Root docs:
  - [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L24) tags SocialMedia and OMD "NuGet". [`CLAUDE.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/CLAUDE.md#L42) names only Abstractions and Aggregates as the ECA
    packages.
  - [`file-references.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.claude/rules/file-references.md#L66) says Ore.Urls is "used by ECA's category path parser". [L67](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.claude/rules/file-references.md#L67) says
    "packable social media". [L82](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/.claude/rules/file-references.md#L82) lists only `Eca.Tests.{Unit,Architecture}`.
  - Nothing in file-references lists Persistence, Registration, Testing or Domain.
- `04-DD3` Social media READMEs and csproj comments:
  - [`Abstractions/README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/SocialMedia/Abstractions/README.md#L7-L9) · [L16-L21](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/SocialMedia/Abstractions/README.md#L16-L21) claim `UrlPrefix`, `HandlePattern` and
    `HandleRegex()` members that do not exist. Rows 16-21 are also malformed: a stray `|;`.
  - The README says each platform project "references nothing", but all reference Platforms.
  - `:3` says the address shapes "are ECA's"; they are Platforms'.
  - `:33-37` says "packed and published" and gives a `dotnet add package`.
  - Each `Telegram/…/README.md:3` claims a handle pattern and a regex.
  - `CheckSocialMediaPlatformIsolation`'s comment ([`Directory.Build.targets`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/Directory.Build.targets#L124-L125)) claims "compiled handle regex".
  - [`social-media.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/SocialMedia/social-media.md#L10) says the constants are "built for all 8".
- `04-DD4` Testing README `:24` ("`Valid` (all five)") and `:75-83` (five checks): `ContentPackageChecks.Valid` runs
  seven ([`ContentPackageChecks.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Testing/ContentPackages/ContentPackageChecks.cs#L26-L27), adding `CategoryBindingsResolve` and `CategoryRoutesDeclared`).
- `04-DD5` Abstractions README:
  - `:10` gives the route pattern as `^/([a-z0-9_-]+/)+$`; the code uses `\z` ([`ContentSourceCategoryConstants.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentSourceCategories/Constants/ContentSourceCategoryConstants.cs#L8)).
  - `:14` lists an `IsValid` member on `ContentSourceKey` that does not exist; it is `StringKeys.IsValid<T>`.
  - `:12` omits `CategoryBindings`.
  - `:48` gives `dotnet add package` for an unpacked project.
- `04-DD6` OMD:
  - [`omd/packages/Abstractions/README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/omd/packages/Abstractions/README.md#L3) says it references `Countries.Abstractions.ToExtract`; the csproj does not.
  - [`omd.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/omd/omd.md#L12) and the README `:7` list an `OrganizationKey.IsValid` member that does not exist.
  - [`omd.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/omd/omd.md#L14) says SCFD uses `IBrand` as `ContentPublisher`; only `BrandSpec` implements it, and the extension maps it.
- `04-DD7` ORE:
  - [`ore/ore.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/ore/ore.md#L5) ("the URL helpers ECA's category paths use") contradicts [L11](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/ore/ore.md#L11) ("nothing yet").
  - [`ore/packages/Urls/README.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/ore/packages/Urls/README.md#L3) says it is "read by ECA (and so by SCFD)"; nothing references it.
- `04-DD8` Test project comments:
  - `Eca.Abstractions.Tests.Unit.csproj:6-9` names "the registry, the ref model … the validators" and "the ECA
    Abstractions and Validation packages"; no Validation package exists.
  - [`Eca.Tests.Unit.csproj`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/tests/Eca.Tests.Unit/Eca.Tests.Unit.csproj#L5-L8) names the publisher, source and category declarations, and social media constants that
    the test does not use.
  - [`EcaSeparationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/tests/Eca.Tests.Architecture/EcaSeparationTests.cs#L135) test name `…UnderTheSourcesNamespace`.
- `04-DD9` `engineering/planning/version-track/v0.4/v0.4.md`:
  - `:15,19-21` list frozen files at dead paths (`to-extract/eca/packages/Validation/…`, `to-extract/validation/…`).
  - `:182` says `content_source_settings.is_declared` tracks declaration, but 089 dropped it
    ([`089 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L80); it is now `content_sources.is_registered`).
  - `:287` names `ContentPublisherConstants.KeyPattern`, which is gone.
  - `:364-367` name `to-extract/validation/` and `Sources.Aggregates`.
- `04-DD10` [`ScfdContentPackageSyncHook.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs#L36) points to `engineering/development/sources.md`,
  which does not exist. The open task [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L655) names `engineering/sources.md`.
- `04-DD11` Family docs and scripts:
  - `engineering/development/sources-family.md`:
    - `:10-12` list only Abstractions and Aggregates.
    - `:24` says Eca.Abstractions references SocialMedia and `Ore.Urls`; `CheckEcaContractReferences` forbids both.
    - `:25` says "no repository or validator yet".
    - `:91` repeats the SocialMedia and Ore.Urls rule.
    - `:103` says to release `Eca.*` on `be-v*`.
  - `engineering/architecture/package-registry.md`:
    - `:12` Module's references omit Eca.Persistence, Registration and SocialMedia.
    - `:17` Eca.Abstractions omits Platforms, OMD and be.ToExtract.
    - `:26` lists Eca.Abstractions as a SocialMedia consumer.
    - It has no Persistence or Registration rows.
  - Scripts: [`packable-projects.sh`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/scripts/packable-projects.sh#L5-L10) and [`verify-release-packages.sh`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/scripts/verify-release-packages.sh#L3-L15) · [L76](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/scripts/verify-release-packages.sh#L76) describe packing ECA
    and a nonexistent `Eca.SocialMedia.Validation`.

## Missing tests

- `04-MT1` (Unit, ECA) The coordinator `ContentPackageSyncService` has no test. It needs a fake `IDataSession` that
  records Begin, Complete and Dispose. Cases:
  - publishers, then sources, then categories, in order;
  - a failing vector or hook returns the failure and never completes the unit;
  - a failed upload opens no unit;
  - hooks run in registration order;
  - the summary counts and `AddedContentSourceIds` hold only additions.

  D notes that the `Result.Failure` branches are untested at every tier; this is the coordinator's share.
- `04-MT2` (Unit, ECA) Source sync:
  - a `PublisherNotStored` conflict;
  - platform and publisher changes as conflicts;
  - a conflicting retired row stays retired;
  - a duplicate key across packages (04-D6);
  - an address held by another key, as a conflict (04-1).
- `04-MT3` (Unit, ECA) Publisher sync:
  - a logo-only change lands in `Updated`;
  - a description-only change;
  - a failed upload returns `Fail`;
  - a declared publisher that a declared source names is not retired (04-4).
- `04-MT4` (Unit, ECA) Category sync: a route-less member and a retired member's row are already C-MT9. Add the
  duplicate binding (04-5).
- `04-MT5` (Unit, Eca.Testing) `CategoryBindingsResolve` and `CategoryRoutesDeclared`: the open [`v0.4.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/planning/version-track/v0.4/v0.4.md#L654). Add the
  new uniqueness rule (04-5) and the `LogoChecks` script vectors (04-6).
- `04-MT6` (E2E or Integration) Verbs:
  - `ocharo status` and `marketplace status` change no row;
  - a failed sync makes setup exit 1 (04-3);
  - provisioner rows survive a boot (C-MT6).
- `04-MT7` (Unit, ScfdAdapters) Run `ContentPackageChecks.Valid` on the set Scfd.Api actually registers, resolved from
  the host's service collection. Today [`ContentPackageDeclarationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/ContentPackageDeclarationTests.cs#L28-L56) checks a hand-listed OLX and Afisha pair.
- `04-MT8` (Architecture) `Eca.Domain` is BCL-only. `Eca.Testing` references only the contract, be Testing and ORE
  Testing. Each social media platform project references Platforms only (04-D9).
- `04-MT9` (Unit, new OMD tier) `OrganizationKey` JSON round trip and refusal of a non-string token. Brand and
  organization spec checks move here (04-D5). Add `UrlParts` tests if Ore.Urls is kept (04-D11).
- `04-MT10` (Integration) A source declared at an address held by a retired row of another key: expect a conflict and
  nothing written. Today the host does not start (04-1, 04-P1).

## False positives

- `.idea/` under `eca/packages/Aggregates` is ignored (`.gitignore:35`) and not tracked.
- `ContentPublisherSyncService.PlanAsync` throws on a missing logo id (`:60-61`), but this cannot happen through the
  coordinator: the map is built by `UploadLogosAsync` over the same `declared` array.
- Logo uploads run outside the scheduler lock, so two booting hosts upload twice. The idempotency key
  `eca:content-publisher-logo:{key}:{sha256}` makes both get one file, and the later plan runs under the lock.
- `next != row` record equality with navigation collections ([`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L73),
  [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L54)): `with` copies the same collection reference, and the rows are detached
  (`AsNoTracking`), so an unchanged row compares equal. The integration no-op test pins this.
- The Ocharo `afisha` web channel and the Afisha package are no conflict. `FindContentSource` falls back by address to
  `afisha_website` ([`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L384-L389); `TryReadUrl` builds the site root), and the mode
  redeclare is skipped because the keys differ ([L153](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L153)).
- `MarketplaceSite.Olx` against `OlxContentPackage`: the keys, URL, name and description are equal today, so nothing
  flips (latent; see 04-D12).
- Duplicate bounds in `ContentPublisherConstants` and `BrandConstants` are pinned equal by
  `ContentPublisherExtensionsTests.BrandBounds_ShouldMatchThePublisherBounds…`.
- Registering a package twice is deduplicated and tested ([`ContentPackageDeclarationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/ContentPackageDeclarationTests.cs#L47-L56)).
- "A host with no packages retires everything": only Scfd.Api and its verbs run the sync, and Scfd.Api always registers
  OLX and Afisha ([`HostConfiguration.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs#L29)). `Scfd.RealEstate.Api` does not run it.
- "A binding's enum is unmapped in the host": SCFD derives its closed category types from the same declarations
  (`ScfdModelContributions.FromBindings`), so every binding is mapped.

## Checked, nothing found

- ECA Abstractions:
  - `ContentSourceKey` and `OrganizationKey` (`IStringKey`, the JSON converter attribute, `ToString`);
  - `ContentPublisherSpec` and `ContentSourceSpec`;
  - `ContentPublisherExtensions.ToContentPublisherSpec`, which is tested, including its other-organization refusal;
  - the `ContentSourceCategoryConstants` route pattern, tested against valid and invalid routes;
  - `ContentPackageDeclaration` defaults.
- Eca.Testing:
  - `ContentSourceCategoryConformance` (ECA values, pinned by `ContentSourceCategoryConformanceTests`);
  - `ContentSourceSpecChecks` and `ContentPublisherSpecChecks` (thorough tests);
  - `UrlChecks`, covered by `Ore.Testing.Tests.Unit`;
  - `OrganizationSpecChecks` and `BrandSpecChecks`.
- Registration plan and apply, beyond the items above and C-C1 to C-C3, D-1 to D-5:
  - add, update, retire and restore by key;
  - restore under the same id (C-FP11);
  - immutable-field conflicts;
  - the empty-plan no-op (integration test);
  - settings seeded only for added sources, with operator state winning ([`ScfdContentPackageSyncHook.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs#L50-L54));
  - the hook's lock placement.
- Isolation targets `CheckEcaContractReferences`, `CheckEcaAggregatesReferences`, `CheckEcaPersistenceReferences`,
  `CheckEcaRegistrationReferences`, `CheckSocialMedia*`, `CheckOmdIsolation` and `CheckOreIsolation` all match the csproj
  files as written. No ECA, OMD or ORE project references SCFD (csproj grep and `EcaSeparationTests`).
- OMD contracts (`OrganizationKey`, `IOrganization`, `OrganizationSpec`, `BrandSpec`, `IBrand`): shapes are consistent;
  the only finding is the untyped brand key (04-D11).
- Social media: the constants alias `PlatformAddressShapes` hosts, so there is one copy, pinned by
  `PlatformAddressShapesTests`. `InstagramPlatform` is consistent with the constants.
