# Repository layer C -- category route transfers, migration 091, partial host registrations, row history

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01); Core links to [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

`SDK:` is the local `wod-sdk-beta.be/engineering/codebase/wod-sdk-beta-be/src/`, which may differ from the pinned
`11.0.45-beta`. A migration named by number sits in `B/packages/Module/Migrations/`. Nothing was built or run.
Cite these findings as `C-C1` (for `C-1`), `C-P1`, `C-D1`, `C-FP1` and `C-MT1`.

Coverage per sub-area (what was checked):

| Sub-area | Checked | Result |
|---|---|---|
| Transfer and swap atomicity | `ContentPackageSyncService`, `ContentSourceCategorySyncService.ApplyAsync`, `EfContentRepository.ApplyAsync`, `IDataSession`/`EfDataSession`, the SCFD sync hook | C-2, D-1, D-2, P-1 |
| Order of updates vs. unique constraints | Added-then-Updated order, deferred route vs. immediate member constraint, EF batching and auto-transactions | sound at HEAD with 091 (FP-1, FP-2); D-1 |
| What 091 changes, Rollback exactness | 086/087/089/091 SQL, runner transaction per file, `MigrationTests` 091 test | exact restore (FP-3, FP-4); tests missing (MT-1, MT-2) |
| Uniqueness rules | `ux_..._source_route` (deferred), `ux_..._source_external` (immediate), FK `(id,key)`, no `ON CONFLICT` or FK uses the route index | FP-5, FP-6; D-3 |
| Partial host registrations | `ApplyEcaConfigurations(mapCategories)`, `AddEcaPersistence`, `ScfdDbContext` contributions and bindings, `AddScfd` session guard, every caller in B | C-2, P-2, D-4 |
| Row history | retire/restore in the publisher and source syncs, provisioners, category plan, deletes in SQL | C-1, C-3, D-3, D-5, FP-7 |

---

## Confirmed defects

### C-1 (medium): the startup sync retires every publisher and source the provisioners declared, and nothing restores them

- Status: open at HEAD `0401a774`; extended by 04-D1, 04-4 and 05-10. The two routes in the fix are interim; the final
  shape is code-health-analysis-2026-12 #2.
- **Where:** [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L63) and
  [`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L82) retire every stored row with
  `IsRegistered && !declared.Contains(Key)`. "Declared" means the registered `ContentPackageDeclaration`s only, and HEAD declares just
  `olx_uz_website` and `afisha_website` ([`OlxContentPackage.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Olx/Declarations/OlxContentPackage.cs#L39-L50),
  [`AfishaContentPackage.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Afisha/Declarations/AfishaContentPackage.cs#L44-L54)). At runtime the provisioners still declare sources and publishers with
  `IsRegistered = true` ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L217-L227) · [L362](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L362)). The Ocharo provisioner declares the
  Telegram and Instagram channels and their publishers ([`OcharoContentSourceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Ocharo/OcharoContentSourceProvisioner.cs#L131-L146)). The marketplace
  provisioner declares the sites and their publishers ([`MarketplaceProvisioner.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/sources/Module/Marketplace/MarketplaceProvisioner.cs#L212-L222)).
- **Why the rows stay retired:** both provisioners declare only when `FindContentSource(...)` or `publishers.Exists(...)` finds no row. A
  retired row is still found, so it is never declared again and keeps `IsRegistered = false`. The verbs run the sync first
  ([`OcharoSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs#L36), [`MarketplaceSetupVerb.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/service/Scfd.Api/Marketplace/MarketplaceSetupVerb.cs#L37)), so even a fresh setup
  retires them before provisioning. The publisher flag reaches the API and console ([`RegistrationMapper.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/RegistrationMapper.cs#L76)).
- **Reproduction:**
  1. Run `ocharo setup --publisher <id>`. It writes `content_publishers(<id>, is_registered=true)` and
     `content_sources(<tg key>, is_registered=true)`.
  2. Restart the host. `SyncScfdContentPackagesAsync` plans `Retired = [<id>]` and `Retired = [<tg key>]` and commits `is_registered=false`
     for both.
  3. Run `ocharo setup --publisher <id>` again. Both rows are found, nothing is declared, and both stay `false` for good.
  4. Marketplace sites behave the same way. 089 renamed `joymee_uz_website`, `hata_uz_website` and `birbir_uz_website`, and all of them are
     retired on the first boot of a 0a54f501+ build.
- **Recommended fix:** until "Setup resolves synced sources strictly by key and stops declaring" (open in `v0.4.md`) lands, take one of two
  routes. Either retire only rows a package once declared (record the origin, e.g. `registered_by = 'package'`, or keep the set of keys the
  packages ever declared), or let the provisioners' declare path restore a retired row (`IsRegistered = true` when found). Add MT-6.
- **Overlap:** part A (aggregates) may also report this. It is listed here because it is the "IsRegistered=false" history rule under
  partial registration.

### C-2 (medium, latent): `AddScfd` reuses any pre-registered `IDataSession`, so the package sync and its route transfers can run outside the ECA writes' transaction

- Status: open at HEAD `0401a774`.
- **Where:** [`ScfdModuleServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdModuleServiceCollectionExtensions.cs#L62-L63) skips `AddDataSession<ScfdDbContext>()` whenever any
  `IDataSession` is already registered, whatever its context. Meanwhile `AddEcaPersistence<ScfdDbContext>()` (line 60) binds every ECA
  repository to `ScfdDbContext`. [`ContentPackageSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPackages/Services/ContentPackageSyncService.cs#L24) begins the unit on the session's own context
  ([`SDK:EfDataSession.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Sessions/EfDataSession.cs#L64-L70) calls `_context.Database.BeginTransactionAsync`), and [`ScfdContentPackageSyncHook.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs#L41-L42)
  takes `pg_advisory_xact_lock` on `ScfdDbContext`.
- **Effect when a host has registered `AddDataSession<HostDb>()` before `AddScfd()`:**
  - Every ECA `SaveChanges` commits on its own, so the sync is no longer atomic and publishers and sources stay written when categories fail.
  - The scheduler lock is taken in autocommit and released at once.
  - A transfer to a new member fails every boot. The insert of B with route `/x/` commits alone while A still holds `/x/`, and the deferred
    check fires at that commit.
- **Reproduction:**
  1. Seed `content_source_categories(src=k, external=a, route='/x/')`. Bind an enum where `A` has `/y/` and the new member `B` has `/x/`.
  2. `services.AddDataSession<HostDb>(); services.AddScfd(); services.AddOlxContentPackage();`, then boot.
  3. Publishers and sources commit. `CategoryRepository.CreateRangeAsync([B])` raises 23505 on `ux_content_source_categories_source_route`.
     With one row that is a `DbUpdateException` from the autocommitted INSERT. With two or more rows it comes from EF's own commit.
  4. The sync throws, the host fails to start, and the earlier vectors are already committed.
- **Caveat:** no host in B does this today. Only the module calls `AddDataSession`. The guard exists precisely to allow it.
- **Recommended fix:** fail fast when the registered session is not over `ScfdDbContext`, for example with a startup check through
  `DataSessionOwners`, or by resolving a module-owned session or `EfDataSession<ScfdDbContext>` for the sync. Alternatively, let the SCFD
  hook begin and own a `ScfdDbContext` transaction when the shared session is foreign. Add MT-7.

### C-3 (low): the category sync rewrites the categories of a source that the source sync left as stored (conflict), including a retired one

- Status: open at HEAD `0401a774`.
- **Where:** [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L31-L35) skips a
  binding only when no row holds the key. Its comment says "A source the source sync left unwritten has no row yet, so its categories wait
  for it". A source that [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L46-L50) left as stored because of a conflict (changed publisher, platform or URL) does
  have a row. That row may still be `IsRegistered=false` from an earlier retirement, since a conflict skips the restore. Its category rows
  are still planned and rewritten.
- **Reproduction:**
  1. Stored state: `content_sources(olx_uz_website, url='https://www.olx.uz/', is_registered=false)` and `categories(olx_uz_website, a, '/x/')`.
  2. The new package declares `olx_uz_website` with another URL and an enum where `A` has `/y/`.
  3. The sync reports `Conflicts=[olx_uz_website]` and leaves the source retired, yet updates row `a` to `/y/` (`CategoriesUpdated=1`).
     The retired source's category history is overwritten while the summary says the source "kept its stored row".
- **Recommended fix:** skip the bindings whose key is in `sourcePlan.Conflicts`, either by passing the plan into
  `IContentSourceCategorySyncService.PlanAsync` or by having it check `source.IsRegistered` after the source apply. Add MT-5.

---

## Plausible (needs a run)

### P-1: a route collision raised at commit surfaces as a raw `PostgresException`, not as a `Result` or a `DbUpdateException`

- **Where:**
  - [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L138) (SaveChanges inside `ApplyAsync`)
  - [`IContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentSourceCategories/Repositories/IContentSourceCategoryRepository.cs#L20) (promises "A success or
    a `ValidationError` with nothing written")
  - [`ContentPackageSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPackages/Services/ContentPackageSyncService.cs#L59) (`unit.CompleteAsync`)
  - [`ScfdContentPackageSyncStartupExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncStartupExtensions.cs#L12-L24) (doc: "a conflict or failure is only logged"; no catch)
- **Mechanism:** since 091 a duplicate final route passes `UpdateRangeAsync`/`CreateRangeAsync` (they return `Ok`) and fails only at
  commit. [`ContentSourceCategoryRepositoryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/ContentSourceCategoryRepositoryTests.cs#L116-L119) shows exactly this. In the sync the
  commit is `CompleteAsync`. [`SDK:EfDataSession.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Sessions/EfDataSession.cs#L261-L269) marks the session `Faulted` with "commit outcome unknown", and the
  `PostgresException` escapes `SyncAsync` and then `ConfigureAsync`, so the host does not start. With no outer transaction and two or more
  rows, EF's own commit inside `SaveChanges` raises it, and the exception is believed not to be wrapped in `DbUpdateException`.
- **Run to confirm:**
  - Call `UpdateRangeAsync([a with {Route="/x/"}, b with {Route="/x/"}])` with no transaction and assert the exception type.
  - Run the package sync with an enum holding two members on one route and assert whether `SyncScfdContentPackagesAsync` returns a failure
    or throws.
- **Fix:** see D-1.

### P-2: `ApplyEcaConfigurations()` with its default `mapCategories: true` and no closed type maps an abstract root, and the category repository then reads nothing without any error

- **Where:** [`EcaModelBuilderExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/EcaModelBuilderExtensions.cs#L16-L24) and
  [`EfContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSourceCategories/Repositories/EfContentSourceCategoryRepository.cs#L16-L19). `IsMapped` is
  derived from the derived types, so with none every read returns empty and every write returns "This host does not map the supplied
  content row".
- **Context:** [`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L82) passes the flag correctly, so SCFD is safe. Any other consumer that forgets its closed types gets
  silently empty categories while rows exist. `ContentSourceEntity.Categories` stays mapped to a type that cannot be materialized, so an
  `Include` would throw.
- **Run to confirm:** build a context that calls `ApplyEcaConfigurations()` with no closed type. Check that `Model` builds, that
  `GetAllAsync()` returns `[]` with rows in the table, and what `Include(s => s.Categories)` does.
- **Fix:** default `mapCategories` to `false`, or throw in the repository constructor when the root is mapped with no derived type.

---

## Design improvements

### D-1: make a route collision a planned, attributed failure instead of a commit-time crash

- **Where:** [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L54-L70). The plan already loads every row of the source and knows the final route of each
  member.
- **Change:** check that the final routes are distinct per source in `PlanOf` and return a `Result` failure that names the members.
  As a backstop for raw writers, have the SCFD hook run `SET CONSTRAINTS scfd.ux_content_source_categories_source_route IMMEDIATE` in
  `OnAppliedAsync` ([`ScfdContentPackageSyncHook.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs#L45)) and map 23505 on that constraint to a `Result` failure
  before `CompleteAsync`.
- **Docs:** rewrite [`IContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentSourceCategories/Repositories/IContentSourceCategoryRepository.cs#L20) as "success means accepted for the transaction; a duplicate final route
  fails the commit".
- **Today:** a collision needs a declaration that breaks kit rule 3 (unique routes), which the tests catch. Nothing catches it at run time.

### D-2: route-less members leave a stale route that blocks a later transfer

- **Where:** [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L61-L62) (`continue`) never updates the row of a member that lost its `[EnumRoute]`.
- **Failure:** if another member later takes that route, the commit fails with 23505 on every boot.
- **Guards today:** only the test kits (`ContentPackageChecks.CategoryRoutesDeclared`, rule 1), and the runtime has none.
- **Fix:** treat a bound enum with a route-less member as a plan failure, matching the entity constructor, which already refuses one
  ([`ContentSourceCategoryEntity{TExternal}.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentSourceCategories/Entities/ContentSourceCategoryEntity%7BTExternal%7D.cs#L30-L31)).

### D-3: route uniqueness that includes retired members forces a retired row's route to be rewritten when the source reuses a path

- **Rules:** kit rule 3 makes routes unique across all members, retired ones included ([`source-categories.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/development/source-categories.md#L126)),
  rule 1 requires every member to carry a route, and the DB unique constraint covers every row.
- **Effect:** when a source drops node `/x/` (member `A` `[Retired]`) and later reuses `/x/` for a new member `B`, the author must give `A`
  an artificial route. The sync then overwrites `A`'s stored route, so its last real address, its history, is lost.
- **Fix:** keep `A`'s last real route (`last_route` or `retired_at` on the row) and exclude retired rows from route uniqueness, using a
  partial unique index on a stored retired flag together with a kit rule "routes unique among live members".

### D-4: the per-host `IsRegistered` flag lives in a shared table

- **Where:** [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L63) and [`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L82). A host with a smaller package set retires the
  others' rows, and the next host with the full set restores them. [`ContentPackageSyncTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/ContentPackages/ContentPackageSyncTests.cs#L112-L115) tests this as intended.
- **Effect:** two lanes or embedding products on one database with different package sets flip `is_registered` and `updated_at` on every
  boot.
- **Fix:** document that one database has one package set, or key registration per host or audience.
- **Related:** a host without SCFD's lock hook (a non-SCFD ECA consumer) has no serialization of concurrent syncs. Two boots then race on
  the immediate member constraint, and one host fails at startup. Document that the `OnBegunAsync` lock is required.

### D-5: a source key rebound to another enum reinterprets old rows

- **Where:** [`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L29-L31) builds the closed type per key from the current binding, and [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L57)
  reads the stored rows as `ContentSourceCategoryEntity<TNew>`.
- **Effect:** if a later release binds key `k` to another enum, rows written under the old enum are read through the new converter.
  - A member name the new enum lacks makes `GetBySourceIdAsync` throw, so the sync fails every boot.
  - A name both enums share (for example `jobs`) is silently re-read as the new member, and its route is overwritten.
- **Fix:** store the enum identity on the row, or freeze key-to-enum bindings with a test-kit snapshot like the member snapshot.

### D-6: lead doc drift

- [`migrations.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/migrations.md#L320) still says "no writer fills it yet" for `content_source_categories`. The package sync has
  written it since `0a54f501`.
- The 091 entry should add that HEAD code depends on 091: on a 090 schema every route transfer fails the startup sync. Startup re-applies
  091, so this matters only for a schema rolled back under running code.

---

## False positives

- **FP-1. "Added before Updated breaks a transfer."** It did before 091: the INSERT hit the immediate unique constraint. With
  `DEFERRABLE INITIALLY DEFERRED` the insert of `B /x/` and the later update of `A` to `/y/` are checked together at the sync's commit.
  [`ContentSourceCategorySyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs#L47-L50) is correct. The repository test
  `Transaction_ShouldAllowANewMemberToTakeARouteReleasedLaterInTheSameSync` covers it.
- **FP-2. "A swap needs a temporary route."** No. Both UPDATEs go in one `SaveChanges`, which EF wraps in its own transaction because
  there are two statements, and the deferred check passes at that commit even without an outer transaction
  (`UpdateRangeAsync_ShouldSwapRoutesWithoutChangingMembersOrCreationOrder`). The member constraint can stay immediate because a member
  never changes on a row ([`EfContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSourceCategories/Repositories/EfContentSourceCategoryRepository.cs#L47-L54)).
- **FP-3. "`DROP CONSTRAINT x, ADD CONSTRAINT x` in one `ALTER TABLE` collides."** No. Postgres runs the drop pass before the add-index
  pass, the runner runs each file in one transaction ([`SDK:MigrationRunnerService.Apply.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Migrations/Bespoke/MigrationRunnerService.Apply.cs#L155-L169)), and
  [`MigrationTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Migrations/MigrationTests.cs#L2691) asserts the final definition.
- **FP-4. "Rollback.sql does not restore 090 exactly."** It does:
  - The constraint name, columns, `NOT DEFERRABLE` and the backing index name `ux_content_source_categories_source_route` all match 086.
    Only the OIDs differ.
  - No rows are touched.
  - Re-adding an immediate constraint cannot fail on data, because the deferred constraint still guarantees uniqueness at rest.
  - The guards (`condeferrable AND condeferred` for Apply, `NOT condeferrable` for Rollback) make both files safe to rerun.
- **FP-5. "A deferrable unique constraint breaks `ON CONFLICT` or a foreign key."** Nothing in B uses `ON CONFLICT` on this table, and no
  FK references `(content_source_key, route)` (grep over `*.cs` and `*.sql`).
- **FP-6. "Uniqueness should be on `(content_source_id, route)`."** It is equivalent. `fk_content_source_categories_content_source (id,key)`
  to `content_sources(id,key)` plus `ux_content_sources_key` make the id and the key one-to-one ([`089 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L42-L43) · [L99-L105](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L99-L105)). A route
  shared by two sources is allowed by design ([`ContentSourceCategoryStoreTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Categories/ContentSourceCategoryStoreTests.cs#L160-L174)).
- **FP-7. "Categories are deleted."** None of the repositories has a delete method (`EfContentRepository` exposes only create and
  `ApplyAsync`). The deletes in SQL are documented:
  - [`089 Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql#L92) deletes rows whose key names no source.
  - 089 rollback-then-reapply loses the categories of a source that has no settings row ([`migrations.md`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/migrations.md#L345-L346)).
  - `086 Rollback` drops the table.
  - The `ExecuteDeleteAsync` cleanup in `source-categories.md` § The category entity applies only to members removed against the
    append-only rule.
- **FP-8. "Partial hosts read other sources' rows as their own type."** The repository's `Rows` filters on the mapped discriminator keys
  ([`EfContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSourceCategories/Repositories/EfContentSourceCategoryRepository.cs#L21-L28)), and `CategoriesOf<T>` filters on its key ([`ContentSourceCategoryQueries.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ContentSourceCategoryQueries.cs#L16-L18)). No
  production code queries `Set<ContentSourceCategoryEntity<T>>()` unfiltered or calls `Include(Categories)`.
- **FP-9. "A host with no categories fails to build or breaks FKs."** `mapCategories: false` ignores `ContentSourceEntity.Categories`, and
  the repository returns empty reads and rejects writes. The DB FK is NO ACTION on delete and no repository deletes sources, so history is
  protected. Covered by `Model_ShouldHoldNoCategoryEntity_WhenTheHostComposesNoSource`.
- **FP-10. "The store test expecting `DbUpdateException` for a duplicate route ([`ContentSourceCategoryStoreTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Categories/ContentSourceCategoryStoreTests.cs#L160-L169)) breaks after
  091."** It should still pass. A single-row `SaveChanges` sends one statement without an explicit transaction, so the deferred check runs
  at that statement's implicit commit and is wrapped as `DbUpdateException`. This holds only for single-statement saves; see P-1. Not run.
- **FP-11. "Restore assigns new ids."** Publishers and sources restore under their stored id
  ([`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L53-L55), [`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L72-L74)). Category rows keep their id because the restored source
  keeps its id and the plan updates rows in place.

---

## Missing tests (item 6 only)

- **MT-1.** 091 with rows: seed two sources and several categories, apply, roll back to 90, apply again, and assert the rows are unchanged
  each time. `CategoryRoutes_ShouldBeDeferredOnlyAfter091...` checks only the constraint text.
- **MT-2.** Rerun the raw scripts: `ExecuteAsync(MigrationSql("091-category-route-transfers", "Apply"))` twice and `"Rollback"` twice
  change nothing. Other migrations have "a rerun changes nothing"; 091 does not.
- **MT-3.** A SQL-level behaviour test across 091: on a 90 schema a two-row swap in one transaction fails, and on the latest schema it
  succeeds. A duplicate final route still fails at commit with `ux_content_source_categories_source_route`.
- **MT-4.** Transfers and swaps through the sync (`ContentPackageSyncTests` or a sync-level integration test) with a test binding whose enum
  moves `/x/` from A to a new member B, a three-way rotation, and a pure swap. Assert ids, `external_key`, `created_at` unchanged and routes
  final. The unit tests in `ContentSourceCategorySyncServiceTests` cover only one stale route and no transfer.
- **MT-5.** A conflicting or retired source with a binding: categories are not written (C-3).
- **MT-6.** Provisioner-declared publishers and sources survive a startup sync, or are restored by the next setup (C-1).
- **MT-7.** `AddDataSession<OtherContext>()` before `AddScfd()` either fails fast or keeps the sync atomic (C-2).
- **MT-8.** Category ids survive retire and restore: an OLX-only host is replaced by a host without OLX, then by an OLX host again, and the
  category ids and `created_at` are unchanged. The existing restore test uses Afisha, which has no categories.
- **MT-9.** A retired member (`[Retired]` / `[RetiredBy]`) keeps its row and still gets route updates. A route-less member makes the plan
  fail rather than leave a stale route (D-2).
- **MT-10.** A route collision through the sync is returned as a `Result` failure (or the documented exception) and rolls back all three
  vectors (P-1, D-1).
- **MT-11.** `ApplyEcaConfigurations()` with the default flag and no closed type (P-2).
