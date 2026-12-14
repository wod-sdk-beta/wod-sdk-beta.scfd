# Repository layer B -- ECA repositories and write safety (items 2 and 5)

*Last updated: 2026-12-14*

Code links pinned to [`0401a774`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/0401a774020ae95c242eab150a75dd75f9d7da01); Core links to [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07).

Part of the [SCFD code-health analysis](code-health-analysis-2026-12.md), which merges duplicates across the 14
reviews and holds the decision queue. Read-only review at `1d54f2fd`; line numbers refer to that commit, and each
confirmed defect carries its status at HEAD `0401a774`. Paths are relative to the repo root:
`B/` = `engineering/codebase/scfd.backend-services/`, `F/` = `engineering/codebase/scfd.frontend-services/`, and a
path that starts with `packages/`, `sources/`, `service/`, `delivery/`, `to-extract/`, `tests/` or `tools/` sits under
`B/`.

Core SDK v11.0.45-beta (`fec927be`); `SDK:` = `wod-sdk-beta.be/engineering/codebase/wod-sdk-beta-be/src/`. A
migration named by number sits in `B/packages/Module/Migrations/`. Nothing was built or run. Cite these findings
as `B-C1`, `B-P1`, `B-D1` and `B-F1`.

Conventions applied: `ef.md` (Tracked writes, Unique writes), `unit-of-work.md` (Limits), `repository.md` (Writes), `access.md`.

What was checked for item 2: base `EfContentRepository` (reads, `CreateAsync`, `CreateRangeAsync`, `ApplyAsync`, guards),
each override (`Rows`, `IsMapped`, `Maps`, `ChangedIdentity`, `ApplyChanges`, key lookups), `AddEcaPersistence`, the
entity configurations (AutoInclude, TPH discriminator), SDK `EfRepository` (the base's `writer`), and f489ffe0.
What was checked for item 5: SDK `EfDataSession`, `DataUnit`, `AuditInterceptor`, `PostgresExtensions`, SCFD context
registration, migration 091 (deferred route constraint), the production callers (`ContentPackageSyncService`, the three sync
services, `ScfdContentPackageSyncHook`, `ModuleRegistrationBroker`) and the Dapper writers of `content_source_settings`.

---

## Confirmed defects

### C1. Lost update: detached updates carry no original concurrency value (all four repositories)

- Status: open at HEAD `0401a774`; also D-T3 and D-D4. No entity maps a concurrency token.
- where: [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L113-L138), with the full-field copies in
  [`EfContentPublisherRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentPublishers/Repositories/EfContentPublisherRepository.cs#L27-L34), [`EfContentSourceRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSources/Repositories/EfContentSourceRepository.cs#L42-L48),
  [`EfContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSourceCategories/Repositories/EfContentSourceCategoryRepository.cs#L56-L60), [`EfContentSourceSettingsRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Repositories/EfContentSourceSettingsRepository.cs#L27-L37).
- what: `ApplyAsync` reads the row again (:114), then copies *every* mutable field from the candidate onto it (:134). EF writes
  every column where the candidate differs from the *current* row, so a stale candidate quietly reverts a concurrent change.
  No entity has a concurrency token (no `IsConcurrencyToken`/`xmin` anywhere in B). This breaks `ef.md` § Tracked writes:
  "must define any separate detached-update ... in terms of allowed fields, relationships and original concurrency values".
- reproduction (publishers; the same applies to sources, categories and settings):
  1. scope A: `p = await publishers.GetByIdAsync(id)` (Description = "D").
  2. scope B: `await publishers.UpdateAsync(p with { Description = "D2" })` returns Ok, and the row now holds "D2".
  3. scope A: `await publishers.UpdateAsync(p with { Name = "N2" })` returns Ok, and the row holds Name "N2", Description "D".
     B's change is lost.
  - settings variant against a real concurrent writer: read the settings (CatalogKey null). The Dapper catalog writer
    [`PostgresContentSourceCatalogRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Catalog/PostgresContentSourceCatalogRepository.cs#L85) · [L146](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Catalog/PostgresContentSourceCatalogRepository.cs#L146) sets `catalog_key = k`. Then
    `settings.UpdateAsync(s with { ModelProcessingModeType = Manual })` writes `catalog_key = NULL`
    ([`EfContentSourceSettingsRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Repositories/EfContentSourceSettingsRepository.cs#L33)).
- what limits it today: both production update paths hold `pg_advisory_xact_lock` (the sync hook at
  [`ScfdContentPackageSyncHook.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs#L41-L42) runs before `PlanAsync`; the broker at [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L270)).
  `IContentSourceSettingsRepository.UpdateAsync` has no production caller yet. The repository contract itself is unsafe.
- fix: treat the candidate's read-time `UpdatedAt` (or a mapped `xmin`) as the original value.
  - set `Entry(target).Property(x => x.UpdatedAt).OriginalValue = candidate.UpdatedAt`, mark the property
    `IsConcurrencyToken()` in each configuration, and return a conflict `Result` on `DbUpdateConcurrencyException`.
  - stop copying `UpdatedAt` in `ApplyChanges`; `AuditInterceptor` stamps it.
  - or, smaller: copy only the fields that differ between the candidate and the caller's original snapshot.

### C2. `UpdateRangeAsync` can return Ok for a write that fails at commit, and its contract says it cannot

- Status: open at HEAD `0401a774`; the lead doc merges it with B-P1, C-P1 and C-D1.
  [`ContentSourceCategoryRepositoryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/ContentSourceCategoryRepositoryTests.cs#L105-L123) still pins the
  commit-time failure.
- where: [`IContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Aggregates/ContentSourceCategories/Repositories/IContentSourceCategoryRepository.cs#L20)
  (`<returns>A success or a ValidationError with nothing written.</returns>`), and [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L138).
  The cause is [`091-category-route-transfers/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/091-category-route-transfers/Apply.sql#L16), which makes the constraint `DEFERRABLE INITIALLY DEFERRED`.
- what: inside any explicit transaction (a raw `BeginTransactionAsync` or an `IDataSession` unit), a duplicate final route
  passes `SaveChangesAsync`, so `UpdateRangeAsync`/`CreateRangeAsync` return Ok. The failure only shows at commit, as a raw
  `PostgresException`. The EF savepoint cannot isolate it, so the caller loses the whole unit and cannot handle the failure
  at the call that caused it.
- reproduction: this already runs in [`ContentSourceCategoryRepositoryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/ContentSourceCategoryRepositoryTests.cs#L105-L123).
  `UpdateRangeAsync([first with { Route = second.Route }])` returns `IsSuccess`, and `CommitAsync` then throws
  `PostgresException` (`ux_content_source_categories_source_route`). In production it reaches [`ContentPackageSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPackages/Services/ContentPackageSyncService.cs#L59)
  (`unit.CompleteAsync`) as an exception, not as a `Result`.
- fix: correct the contract docs on `UpdateRangeAsync` and `CreateRangeAsync`: "inside a transaction a route conflict
  surfaces at commit". Have the unit owner map SQLSTATE 23505 on `ux_content_source_categories_source_route` at commit to
  a validation or conflict error (sync: catch around `CompleteAsync`). Alternatively, at the end of
  `ContentSourceCategorySyncService.ApplyAsync`, run `SET CONSTRAINTS scfd.ux_content_source_categories_source_route IMMEDIATE`
  inside a savepoint and map the 23505 there. Put the check after both writes, so the create-then-release order keeps working.

---

## Plausible

### P1. A standalone multi-row route conflict escapes as raw `PostgresException`, not `DbUpdateException`

- where: [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L138) (`UpdateRangeAsync`), and `CreateRangeAsync` via SDK [`EfRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Repositories/EfRepository.cs#L88-L89).
- what: with no caller transaction, EF opens its own transaction for 2 or more commands. The deferred unique check then
  fails inside EF's `CommitAsync`, which EF does not wrap, so the caller gets a `PostgresException`. A 1-row write has no
  transaction, so the check fails on the statement itself and arrives wrapped as `DbUpdateException`
  ([`ContentSourceCategoryStoreTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Categories/ContentSourceCategoryStoreTests.cs#L160-L170)). Handlers that catch `DbUpdateException` miss the multi-row case.
  The tracker stays clean either way (finally :141-145), and Postgres rolls the transaction back.
- run to confirm: integration test, no transaction, seed A=/a/, B=/b/ and C=/c/, then call `UpdateRangeAsync([A->/c/, B->/x/])`.
  Assert the exception type, that nothing changed, and that `ChangeTracker.Entries()` is empty.
- fix: catch both forms in one helper (unwrap `DbUpdateException`, or take a bare `PostgresException` 23505) and map it to a
  `Result`, or apply the immediate check from C2.

### P2. `IDataSession` treats a deterministic deferred-constraint commit failure as "outcome unknown"

- where: [`SDK:EfDataSession.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Sessions/EfDataSession.cs#L261-L270) (sets `_commitOutcomeUnknown` on any commit exception) and :386-409.
- what: in the C2 case, the sync unit goes `Faulted`. Disposal then rolls back an Npgsql transaction that has already
  completed, which most likely throws and gets logged as `UncertainCommitCleanupFailed`. Operators see an "uncertain commit"
  for a commit that is known to have rolled back.
- run to confirm: `session.BeginAsync`, then a colliding `UpdateRangeAsync`, then `CompleteAsync`. Assert the exception,
  `session.State`, the logged events, and that no row changed.
- fix (SDK): classify a `PostgresException` whose SQLSTATE class is 23 (integrity) at commit as a known rollback
  (`RolledBack`), not unknown.

### P3. The broker persists source rows that `ContentSourceValidator` rejects (it writes them through the settings navigation)

- Status: unchanged at HEAD `0401a774`; the run still settles it. Both provisioners call this path in production (lead
  doc, Conflicts).
- where: [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L213-L240) (inserts the source as a graph via
  `db.ContentSourceSettings.Add(row)` with `ContentSource` set) and :285-289 (updates the tracked source via
  `row.ContentSource`, loaded tracked by `FromSql` at [L305-L309](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L305-L309) plus AutoInclude).
- what: these are the only paths where a settings write touches the source row. They skip
  `IContentSourceRepository.CreateAsync`/`UpdateAsync`, so they skip the platform/read-method rule
  (`ContentSourceValidator.cs`, `PlatformReadMethods.Of`, which nothing under `B/packages/Module` calls) and the identity guard.
- run to confirm: `DeclareContentSourceAsync` with `PlatformInstanceType.Instagram` and `ReadMethod = Page`, which
  [`ContentSourceRepositoryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/ContentSourceRepositoryTests.cs#L51-L52) shows the repository rejects. Expect the row to persist.
- fix: create the source through `sources.CreateAsync` and the settings through `settings.CreateAsync` inside one explicit
  unit. On redeclare, call `sources.UpdateAsync(source with {...})` and `settings.UpdateAsync(...)`. Load the locked settings
  with `.AsNoTracking().IgnoreAutoIncludes()`.

### P4. Tracked rows left behind by the broker turn later ECA writes in the same scope into exceptions

- where: [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L305-L309) (tracked settings plus source, never cleared after commit at [L290](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L290)) and :240/:243
  (the inserted graph stays tracked after a successful `SaveAsync`). The guard is [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L124-L125).
- what: in the same DI scope, a later `sources.UpdateAsync` or `settings.UpdateAsync` for that id throws
  `InvalidOperationException("Apply changes to the tracked row ...")`. No current flow is known to do this.
- run to confirm: in one scope, redeclare an existing source, then call `sources.UpdateAsync(...)` for it.
- fix: the same as P3 (no-tracking loads), or `ChangeTracker.Clear()` after the broker's commit.

### P5. A retrying execution strategy in non-SCFD consumers (double insert after an ambiguous commit)

- where: [`SDK:PostgresExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Postgres/PostgresExtensions.cs#L24) · [L44](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Postgres/PostgresExtensions.cs#L44) (`EnableRetryOnFailure(6)`). SCFD itself does not
  enable retries ([`ScfdModuleServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdModuleServiceCollectionExtensions.cs#L47-L53)), and [`EfDataSession.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/Sessions/EfDataSession.cs#L40-L43) refuses one.
- what: a host that composes `AddEcaPersistence` over a context built with `UseNpgsqlConventional` runs eager writes under
  the retrying strategy. If a connection drops after COMMIT, `CreateAsync`/`CreateRangeAsync` (client-generated Guid keys)
  are re-sent and fail with a PK/unique violation even though the row exists. Updates are idempotent. `AddDataSession`
  throws at construction, so `ContentPackageSyncService` cannot resolve in such a host.
- run to confirm: toxiproxy (or similar) cutting the connection right after COMMIT during `CreateAsync`.
- fix: document in `B/to-extract/eca/packages/Persistence/README.md` that the consumer context must not retry (or must wrap whole use-cases in
  `strategy.ExecuteAsync`), and treat a PK violation on create as "already written" when the row's values match.

---

## Design improvements

- D1 [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L43-L76) -- a unique violation on create escapes as `DbUpdateException`, so the caller catches it
  ([`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L371-L377)), which `ef.md` § Unique writes forbids. Fix: save through
  `TrySaveChangesUniqueAsync(candidate)` ([`SDK:UniqueSaveExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Uniqueness/Extensions/UniqueSaveExtensions.cs#L38))
  and return a conflict `Result`; this also gives the savepoint-scoped rollback outside a unit.
- D2 [`EfContentSourceSettingsRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Repositories/EfContentSourceSettingsRepository.cs#L21-L37) -- known store rejections come back as exceptions, not `ValidationError`:
  an unseeded `RetentionClass` (FK) and a non-JSON `CapabilityPolicy` (jsonb, 22P02). The tracker stays clean (finally /
  detach) and the database is unchanged, but the `Result` contract of `repository.md` § Writes is broken. Fix: validator
  rules (JSON parse; retention class from the seeded set) or map the named FK. The validator itself is sibling A's area.
- D3 [`EfContentSourceSettingsRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Sources/Repositories/EfContentSourceSettingsRepository.cs#L29-L35) -- `UpdateAsync` writes `Status` and `StateSince` without the scheduler
  advisory lock and row lock that the broker's status write takes ("a successful pause cannot race a new run",
  [`ModuleRegistrationBroker.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L268-L272) · [L305-L307](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs#L305-L307)). It also writes `CatalogKey`, which the Dapper `StampAsync` writes too
  ([`PostgresContentSourceCatalogRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Catalog/PostgresContentSourceCatalogRepository.cs#L85), unlocked), so EF and Dapper write the same aggregate
  (`access.md` § Providers). Fix: drop operator state and `CatalogKey` from `ApplyChanges`, or expose a dedicated
  operation that takes the lock.
- D4 interface shape -- categories expose only `UpdateRangeAsync`; publishers, sources and settings expose only `UpdateAsync`.
  [`ContentSourceSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentSources/Services/ContentSourceSyncService.cs#L75-L79) (and the publisher sync) loops single updates: N reads and N saves, and outside a unit a
  late validation failure leaves earlier rows written. Fix: give each repository `UpdateRangeAsync` over `ApplyAsync`.
- D5 [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L148-L169) -- `BatchError` and `CandidateError` (and the "does not exist" and identity failures
  at :119/:121) report `Property = "Id"` without the `[index].` prefix that the SDK and `ValidateEach` use, so a batch caller
  cannot tell which row failed. Fix: pass the index and prefix it like `DetachedGraphError`.
- D6 all four `ApplyChanges` -- `UpdatedAt` is taken from the caller and is correct only because SCFD registers
  `AuditInterceptor` ([`ScfdModuleServiceCollectionExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/ScfdModuleServiceCollectionExtensions.cs#L53)). The extracted package does not state that requirement.
  Fix: make `UpdatedAt` store-owned (see C1) or document the interceptor as required in `B/to-extract/eca/packages/Persistence/README.md`.
- D7 `EfContentRepository.cs` (all awaits) -- this package is due to move into the SDK, but it omits
  `ConfigureAwait(false)`, which the SDK `EfRepository` uses throughout. Fix: align before extraction.
- D8 [`ScfdDbContext.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Persistence/ScfdDbContext.cs#L91) (outside this review's files, reported only) -- the EF model points
  `pipelines.content_source_id` at the settings primary key (`Id`), while the store's FK targets `content_sources(id)`
  ([`090-content-source-rename/Apply.sql`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/packages/Module/Migrations/090-content-source-rename/Apply.sql#L64-L65)). This is a required relationship with the default Cascade. Fix:
  `HasPrincipalKey(settings => settings.ContentSourceId)` or map the FK to `ContentSourceEntity`.

---

## False positives

- F1 "a settings update re-writes the source row through AutoInclude" -- no. The stored row is read with
  `IgnoreAutoIncludes()` ([`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L114)), and `Entry(target).State = Unchanged` ([L133](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L133)) attaches only the
  root. The candidate's navigations are never attached. [`ContentSourceSettingsRepositoryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/ContentSourceSettingsRepositoryTests.cs#L16-L37) covers this.
- F2 "a source update re-inserts or modifies its publisher or categories" -- no. The same mechanism applies, and
  `ApplyChanges` copies scalars only ([`EfContentSourceRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSources/Repositories/EfContentSourceRepository.cs#L42-L48)). Fix-up onto tracked principals changes no FK,
  so nothing is written.
- F3 "a create inserts a graph" -- no. SDK [`EfRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Repositories/EfRepository.cs#L62) · [L83](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Repositories/EfRepository.cs#L83) rejects any non-null or non-empty navigation
  (`DetachedGraphError`, :175-196) before `Add`; [`ContentSourceRepositoryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/ContentSourceRepositoryTests.cs#L31-L55) covers this.
- F4 "`Update()` on graphs" -- no repository calls `Update` or `Attach` any more. The old category `Set.Update(category)`
  was removed in f489ffe0.
- F5 "a rejected write leaves the tracker dirty" -- no. Validation failures return before any attach. A failing save is
  detached in `finally` (:53-56, :71-75, :141-145), and candidates are never tracked. Covered by
  [`ContentPublisherRepositoryTests.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Repositories/ContentPublisherRepositoryTests.cs#L27-L51).
- F6 "an immediate-constraint failure inside a unit poisons the Postgres transaction" -- no. EF auto-savepoints are on
  (nothing in the SDK or B disables `AutoSavepointsEnabled`) and roll back to the savepoint, so the unit stays usable.
- F7 "retries double-apply in SCFD" -- no automatic retries (see P5), and `SyncAsync` re-plans from fresh reads. A re-run
  after an uncertain commit is a no-op for rows that landed.
- F8 "category reads break on other hosts' discriminators" -- `Rows` filters to the mapped keys
  ([`EfContentSourceCategoryRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/ContentSourceCategories/Repositories/EfContentSourceCategoryRepository.cs#L21-L28)), including the stored lookup at [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L114).
- F9 "pending-change and tracked-copy guards throw instead of returning `Result`" -- this is deliberate, a programming
  error, and matches SDK `EnsureNoOtherChanges` ([`EfRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Repositories/EfRepository.cs#L162-L173)).
- F10 "`ChangedIdentity` can throw on a null `Url` or key" -- the validator runs first (:105, before :120) and rejects null.
- F11 "a read path is tracked" -- every read goes through `Rows` (`AsNoTracking` at :24), including `GetByKeyAsync`,
  `GetByPublisherIdAsync`, `GetBySourceIdAsync` and `GetByContentSourceIdAsync`.

---

## Missing tests (items 2 and 5 only)

- two-scope stale candidate for publishers, sources and settings: expect a conflict (fails today, documents C1). Include
  settings against the Dapper `catalog_key` writer.
- pending change guard: an `Added` or `Modified` entity of another type in scope makes `UpdateAsync`, `UpdateRangeAsync` and
  `CreateAsync` throw, and neither row is written.
- tracked same-key guard ([`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L124)): load a source tracked, then `UpdateAsync` throws. Add the
  broker-redeclare-then-update scope (P4).
- tracked candidate: `CreateAsync` and `UpdateAsync` with an attached row return "Supply a detached content row".
- unique violation on `CreateAsync` (duplicate publisher key, source key, address): tracker empty afterwards, a second
  create in the same scope succeeds. Then the same inside an `IDataSession` unit: the unit continues and commits the other writes.
- FK violation on settings (unseeded `RetentionClass`) for `CreateRangeAsync` and `UpdateAsync`: exception type, clean tracker,
  nothing written.
- standalone duplicate final route, 1 row and 2 or more rows: exception type and nothing written (P1).
- the same through `IDataSession` / `ContentPackageSyncService`: what `CompleteAsync` throws, the session state, the logs (P2).
- an abandoned `IDataSession` unit after `CreateAsync` and `UpdateAsync`: retry in the same scope succeeds. Today only a raw
  transaction rollback of `UpdateAsync` is tested.
- source `UpdateAsync` with `ContentPublisher` and `Categories` populated and edited: no publisher or category write (the
  settings equivalent exists).
- `AutoDetectChangesEnabled = false` path ([`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L108-L109) · [L136-L137](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/0401a774020ae95c242eab150a75dd75f9d7da01/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L136-L137)).
- broker `DeclareContentSourceAsync` with an unsupported read method (P3).
