# `UpsertRangeAsync` — range upsert spec

*Last updated: 2026-12-23*

Core examples use [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07) (`11.0.45-beta`).
Build against SCFD's [current pin][pin] (`11.0.46-beta` on 2026-12-16).

A repository write that inserts or updates a range of entities by their unique key and reports what happened to each.
SCFD's publisher sync is the first consumer, followed by sources and categories. ECA supplies portable
declarations and access models. [SourceCollection.Abstractions][models] holds the public read contracts,
including `ContentPublisherDto`. The DTO belongs to the registration broker and HTTP response. Repositories
accept stored entities. Neither the DTO nor a package spec is a repository input.
[SourceCollection.Aggregates][aggregates] holds the stored model, repository interfaces and entity validators.
`Scfd.Module` supplies the PostgreSQL implementations, EF mappings, transaction, range validation and startup sync.

**Implementation status.** Steps 1 to 7 of the [implementation order](#implementation-order-for-claude) are built and
committed (`85912d02` to `ad6e9d1d`). The three repositories write only through
`UpsertRangeAsync`, the startup sync is their one caller and setup looks sources up. Entity-returning SQL, independent
writes and the [SDK extraction](#12-placement) stay for later. The [shared writer][writer] remains staged and unused.
[Implementation results](#implementation-results-2026-12-18) and the [original rehearsal](#rehearsal-results-2026-12-17)
are below. The [guarded upgrade](../../../deployment/deployment.md#upgrade-a-legacy-database) passed both the
[synthetic rehearsal](#synthetic-upgrade-2026-12-18) and the rehearsal on
[restored copies of Haven, Ocharo and BirBir](#guarded-upgrade-on-restored-copies-2026-12-18).
Haven's maintenance window, disk capacity and package choices remain open.

**The registration flag is gone (2026-12-23).** `IsRegistered` and both `is_registered` columns are dropped
([migration 092](../../../codebase/scfd.backend-services/packages/Module/Migrations/092-host-source-availability/Apply.sql)).
A row says what is stored. [`EligibleContentSources`][eligible] says what this host may run. Nothing is retired or
restored, so no restored count exists. The publisher, source and category sync services build their rows inside
`SyncAsync`; their plan records are deleted. The dated probes, rehearsals and results below ran with the flag and
are kept as evidence.

### When implementation starts

- [x] Claude sends the following request to the **ai setup** chat and records the handoff in v0.4 (sent 2026-12-17).

  > For substantial redesigns, iterate on a design in the active version folder before replacing working code.
  > Separate confirmed decisions from proposals. Walk representative callers, failure cases and ownership
  > boundaries. Test uncertain assumptions with small probes. Agree the contracts, acceptance tests and
  > implementation order, then build from that versioned design. Use SCFD v0.4 range upserts as the example.
- [x] Align WoD's `naming.md`, `repository.md` and `options.md` examples with
  [the closed contract](#2-choosing-the-stored-value). One projection uses `UpsertRangeAsync` for either
  IDs or entities. Reserve `Returning` for an additional projection. Both use `UpsertRangeOptions`.
- [x] Add the [audit timestamp rules](#11-tracking-and-audit-timestamps-decided) to WoD's repository convention
  for range writes. Cover EF `SaveChanges`, direct SQL, no-ops and one timestamp per logical range.

### Implementation order for Claude

1. **Shared behavior.** Use the staged [contract](#3-return-shape) and [tests][contracts]. Update WoD's
   repository and validation rules for partial validation, audit and typed failures. Add the
   [result assembler](#result-assembler) to the staged runtime and exercise both output types without a
   database. Keep the [range validator][validator] in `Scfd.Module` until all three repositories use it.
2. **Ownership.** Apply the [publisher-key rule](#publisher-key-ownership) in package tests and during
   startup composition. Keep the existing transaction lock and immutable relationship checks.
3. **Publishers.** Add `IUpsertRangeRepository<ContentPublisherEntity, Guid>` to `IContentPublisherRepository`
   and implement it in `PostgresContentPublisherRepository`. Update the
   [aggregate reference check](#12-placement) for `WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract`. Prove
   [SQL](#atomic-writes), identity checks, auditing, readback and rollback against PostgreSQL 19. Keep the public
   DTO out of the write path.
4. **Sources, then categories.** Reuse the transaction and result assembly. Supply each repository's SQL,
   mapped keys, entity validator and constraint mapping. Exercise source identity and deferred route transfers.
   Keep operator settings under the existing hook.
5. **Sync.** Follow the [sync sequence](#sync-sequence). Replace the old create/update loops, remove
   retirement on omission and propagate failures through all three entry points. Exercise the
   [integration checks](#integration-checks-before-switching-sync-proposed).
6. **Eligibility and setup.** Gate the three [pipeline paths](#registry-ownership), scope the post-sync steps and
   move setup to lookup only. Then remove `DeclareContentPublisherAsync`, `DeclareContentSourceAsync` and the create
   and update methods of the three content repositories. Give tests that declare through them a test helper.
7. **Verification.** [Rehearse the upgrade](#database-rehearsal) before deploying the new startup behavior.
   Record projects, filters, pass and skip counts and remaining blockers in v0.4. Separate probes from
   repository tests. Leave [SDK extraction](#12-placement), publication, full pipeline design and
   entity-returning SQL for later.

---

## Decided

- The repository validates every item before writing. With atomic validation, any rejection prevents all writes.
  With per-item validation, keep each rejection at its original index and send only valid items to either database
  mode. If none qualify, issue no SQL (developer 2026-12-15). See [processing rules](#processing-rules).
- Registry test projects run [ContentPackageChecks][checks] over the shipped specs, declaration keys, references,
  logo contents and category bindings. Production sync consumes these declarations without running spec validators.
- Repositories validate the **entities** and each entire input range. The sync resolves stored parents
  under the lock. SQL enforces the final identities and constraints. These checks depend on database
  state or on the assembled write set and remain necessary after package tests pass.
- Entity validators live in `Scfd.SourceCollection.Aggregates`. Their [shared key rule][key-rule] comes from
  the staged backend SDK. Keep the draft [SCFD range validator][validator] in `Scfd.Module` during review.
- Both projections accept `IReadOnlyList<TEntity>`. Its count and indexer define the original position of each
  failure. An `ICollection<TEntity>` alone supplies no indexer. Keep the inputs stable for the call.
- Omission leaves stored rows untouched. Only the owning registry can change a record. A host runs pipelines
  only for sources in its current successful registration. See [registry ownership](#registry-ownership).
- Each successful item returns `UpsertOutcomeModel<TValue>` with `ActionType` and `StoredValue`. Return the
  actual stored ID even when unchanged. The closed [interface](#2-choosing-the-stored-value) selects the output.
- Stage the common contracts in `WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract`. Migrate Core's single-row
  outcome and callers during [extraction](#12-placement). Keep `RangeProcessingMethod` in the kernel.
- Keep ordered item results and a nonempty failure list for atomic failures. Use the indexed subtype only
  for known inputs. See [collection and failures](#collection-and-failures).
- `IRangeValidationOptions.ValidationProcessingMethod` and `IRangeWriteOptions.WriteProcessingMethod` each
  use `RangeProcessingMethod { Atomic, PerItem }`. `IRepositoryRangeWriteOptions` combines the two.
  Accept `UpsertRangeOptions options = default` as a per-call `readonly record struct`. Both default to atomic.
- SCFD supports only atomic writes. `WriteProcessingMethod = PerItem` throws `NotSupportedException` at entry.
  The lower-level shared writer supports independent writes. Validation mode remains independent.
- Name repositories after the storage engine, for example `PostgresContentPublisherRepository`. One
  implementation may use EF Core and Dapper together.

---

## Before the build

The state this design replaced, kept as the reason for each rule. Its links open today's files, which hold neither
`ContentSourceSyncPlan` nor `IsRegistered`.

- the sync inserts new publishers in one `CreateRangeAsync`, then updates the rest one `UpdateAsync` each --
  [`ContentPublisherSyncService.cs`](../../../codebase/scfd.backend-services/packages/Module/ContentPublishers/Services/ContentPublisherSyncService.cs)
- Core's `UpsertAsync` is single-row and reports `Updated` even when no value changed --
  [`UpsertExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Uniqueness/Extensions/UpsertExtensions.cs#L82-L84)
- Core's `UpsertOutcome<TEntity>` and `UpsertAction` live in `Data.EntityFrameworkCore`.
  Provider-independent contracts belong in `Data.Abstractions`.
- updates copy every mutable field from a possibly stale copy with no concurrency check --
  [`PostgresContentRepository.cs`](../../../codebase/scfd.backend-services/packages/Module/Persistence/Repositories/PostgresContentRepository.cs)
- `content_publishers` holds a second unique index on `lower(name)` that no validator knows

#### Startup failure path

The [source planner][source-plan] records a missing publisher or a change of publisher, platform or URL in
`ContentSourceSyncPlan.Conflicts`. It skips the proposed source write but still counts the key as declared.
For example, a package supplies a new URL under the existing OLX source key. The proposed URL change is
the conflict. The old source stays registered if it was registered before this run.
The [coordinator][sync] copies those conflicts into a successful summary. The [category planner][category-plan]
looks up the key again and can update categories on the old source. A conflict exists in memory for that run.
There was no stored rejection state. `IsRegistered` recorded membership and pipeline switches controlled collection.

Separately, the coordinator can return a failure on an upload, repository or settings operation.
[The startup extension][startup] logs and returns it. [API startup][host], [Marketplace setup][marketplace]
and [Ocharo setup][ocharo] currently discard it. A returned failure does not throw.

**Required for the services pass.** Startup requires a successful commit (developer 2026-12-16).
An empty host has nothing to commit and succeeds.

1. Run sync with atomic validation and writes. Fail a conflicting plan before applying it, even when
   `IsEmpty` is true. Require an accepted, registered publisher for each declared source and an accepted,
   registered source for each binding. Never satisfy a missing parent with a stale row or skip the binding.
2. On any plan, repository or settings failure, stop immediately. Dispose the uncommitted transaction,
   including earlier publisher writes. Do not run later stages or report committed counts. A failure before
   the transaction needs no rollback. Database rollback cannot undo an external Files upload.
3. The API must consume the result and abort before catalog or section reconciliation, pipeline seeding and
   readiness. Both setup verbs must parse arguments first, skip sync for read-only commands and exit nonzero
   without provisioning if sync fails. Stopping the host after a successful partial commit is too late.
4. Propagate cancellation and exceptions. Report lost commit acknowledgement as unknown. Never retry startup
   automatically. The sync boundary emits the terminal event once using safe codes, stage and proven positions.
   Keep raw error text out of logs and avoid a second event at the host.

**Reproduction on PostgreSQL 19.0.** A disposable database with fake Files and real SCFD sync seeded one OLX
publisher, one source and 917 categories. After changing the stored URL, publisher description and one route,
sync returned success with one conflict. It committed the publisher and route updates and kept the old URL
and `IsRegistered = true`. Running sync with zero packages then retired both the publisher and the source.
After restoring the matching URL and declaring the source without its publisher, sync reported zero conflicts
and restored the source under the retired publisher. The foreign key still matched the publisher's ID and key.
Adding a second declaration with the same keys and a different source name produced four duplicate-key
findings in package tests and zero runtime conflicts. The first name won. Removing the sole settings row
and repeating the valid sync succeeded with zero settings rows remaining.

#### Registry ownership

**Confirmed (2026-12-16).** A registry writes only its own records. Each host uses exactly the packages
loaded for this startup. There is no expected package list. Package absence never changes a stored row,
including its operator switches, category routes, timestamps, settings, pipeline state or history.
An empty host succeeds with no Files calls or sync writes and no runnable pipelines. Archive and cleanup
belong to a [separate backlog item](../../backlog.md#sources).

The [integration test][sync-tests] of that time required the opposite. In a PostgreSQL 19 probe, loading OLX and
Afisha and then only OLX retired Afisha's publisher and source. Reversing the test and removing OLX
retired its publisher and source too. Reintroducing OLX restored both. The complete contents of all
917 OLX category rows and the OLX settings row stayed identical across those boots. The retirement
assertions are gone: a row stays when its package is not loaded, and a returning package reuses its IDs.

**A second writer after sync.** A separate PostgreSQL 19 probe stamped OLX settings with `test.olx` and
left its catalog switch absent. On an Afisha-only host with no catalog offering that key, sync left the
switch absent. [Catalog reconciliation][reconcile] then inserted `false` with `updated_by = unregistered`.
Syncing both packages again left it off. [The catalog SQL][catalog-store] scans all stamped settings and
keeps existing switches on conflict. This probe called the two services directly. Test API startup too.

| Input this boot | Stored data | Collection on this host |
|---|---|---|
| A and B | Each registry may reconcile its own declarations. | Only committed, eligible sources of A and B. |
| Only A | Leave B completely untouched. | No B pipeline may run, even from a persisted schedule. |
| None | Perform no reconciliation. | No runnable pipelines. |
| B returns | Read back the same IDs. Preserve settings and operator switches. | Apply B's current declarations and existing switches. |
| A and B claim one publisher, source or conflicting binding | Reject the composition before Files or SQL. | Startup fails before scheduling. |
| A's source names a publisher outside A, or A binds another registry's source | Reject even if the referenced row is stored. | Startup fails before scheduling. |

**SCFD ownership confirmed (2026-12-16).** Each [publisher registry][catalog] declares its publisher,
all of its sources and their category bindings, as in [OLX][olx] and [Afisha][afisha]. Adapters can
ship separately. Reject a source referring to a publisher in another registry, even if both registries
are loaded. Check ownership before flattening declarations or calling Files. Never use a stored publisher
to satisfy a missing declaration. Preserve [ECA's generic cross-package resolution][references].

#### Publisher key ownership

**Confirmed for v0.4 (2026-12-17).** A registry's identity is its one publisher's canonical
`OrganizationKey`. Hosts load trusted SCFD packages. Enforce the following rules.

1. Pin each package's publisher key independently in its tests, as [OLX][olx-pin] pins `olx_uz` and
   [Afisha][afisha-pin] pins `afisha`. A test using the declaration's own constant on both sides cannot
   catch a key change. Exercise every new registry alone and in the [combined test][package-tests].
2. Before flattening, `DistinctBy`, Files or store access, require exactly one publisher per declaration.
   Every source must name that publisher. Every binding must name a source declared there. Reject duplicate
   claims by distinct declarations, even if their values are identical. Re-registering the same declaration
   instance remains idempotent. Registry tests own spec validation. Hosts need no expected package list.
3. Resolve parents only from accepted inputs. Upsert by canonical key and reuse the stored ID. Verify the
   immutable publisher ID and key on each source and source ID and key on each category in preflight,
   SQL and readback. Route setup through the same sync until [the broker][broker] becomes lookup only.
4. Hold one transaction-scoped [sync lock](#8-concurrency-decided). Add no concurrency token,
   `owner_registry_key`, owner migration, scoped ownership lookup or extra field on a spec or entity.

**Limit of the check.** A later build declaring the same publisher key is treated as the same registry.
A different package loaded alone could therefore update that publisher. A project setting would be a
second value supplied by the same package. Project and assembly names can change. At runtime both
[declaration objects][declaration] report the shared ECA contract assembly. Keep these names out of
ownership decisions. [Revisit independent ownership](../../backlog.md#sources) before independently
distributed registries share a writable store.

#### Registration and counts

Omission leaves a publisher or source untouched, even when the rest of its registry loads. No stored and declared
keys are compared, and the [summary][summary] and [log event][startup] count neither retirements nor restorations.
A retired category enum member retains its historical row and follows the separate category rules.

| Current input and stored state | Result |
|---|---|
| No declaration | No write or counter. The host cannot run this source. |
| New key | Count `Inserted` as added. Use the stored ID. |
| Present again after absence, identical data | Return `Unchanged` and reuse the ID. |
| Changed mutable data, after an absence or not | Count `Updated` and keep the ID. |

Publish the eligible source IDs only after commit. Hold them in a Module singleton that starts empty.
Intersect this set with enabled pipelines and catalog switches at dispatch. A stored row alone
cannot make a pipeline runnable. Other hosts keep their own eligible sets. Delivery, search, tagging and
extraction of stored posts continue. Test hosts that create sources directly supply their eligible IDs.

**After commit.** Pass the accepted source IDs to the three follow-up steps in [HostConfiguration][host].
Skip all three for an empty set. Limit catalog stamping and both catalog inserts to accepted sources.
Never infer a shared switch from a catalog key missing on one host. Preserve operator choices. Scope
[section creation][sections] and [stage seeding][seed] to the same IDs, including seeds by pipeline ID.
The API currently loads OLX and Afisha directly. [A source without a package](#sources-without-a-package) cannot
run after setup moves to lookup only. A setup-created row alone makes nothing eligible.

**Pipeline eligibility.** Use the committed set for this host in all three paths. In [RunScheduler][scheduler]
filter before `LIMIT 100`. In [WorkClaimer][claimer] filter both queued and expired leases before `LIMIT 1`
and row locking. For example, bind a typed array to `p.content_source_id = ANY(@eligible_ids)`. In
[RunPlanner.QueueAsync][queue] check the source again before creating or reusing a run. This covers
[manual starts][manual] as well as schedules. An empty set permits no work. A host skipping an absent
source must leave due times, leases, retry counts and run status untouched for other hosts.

**Composition tests.** Test package declarations together before any planner calls `DistinctBy`.
Each source can bind at most one external enum and each enum belongs to one source.
[ContentPackageChecks.Valid][checks] accepted two different enums for OLX in both orders.
[EF model construction][contributions] rejected both. Add the missing check to package tests, within
and across packages. Repeating one identical binding for the same owner is harmless. Calling
`AddOlxContentPackage` twice contributes one declaration. Separate duplicate claims must fail.

#### Sources without a package

The host registers only [OLX and Afisha][registered], and both have packages. The gate therefore stops no source that
runs today. Registering another source again needs its package in the same change. Declare the **stored** source key,
read from a copy of the target database: setup built keys as `{publisher}_{channel}` and one stored source can serve
several channels. A different key inserts a second row at the same address and fails `ux_content_sources_address`.
A rename needs its own migration first, as in [089][addresses]. A different URL, platform or publisher also stops
startup.

#### Sync sequence

1. **Composition.** Resolve one snapshot of the registered declarations. Check [publisher keys and
   references](#publisher-key-ownership). Keep declaration shape, logo and enum validation in package tests.
   Empty input publishes an empty eligible set without Files calls or a write transaction.
2. **Files.** Verify each existing logo's hash through Files before reuse. Upload for a new publisher,
   a changed hash or a confirmed missing file. Any other lookup failure or a failed upload stops sync and
   startup, even if the declared logo appears unchanged. Keep the content-based idempotency key for the next
   startup. Do all Files calls outside the database transaction. An outage cannot be treated as a missing file.
3. **Transaction.** Take the sync lock in the scoped transaction and re-read the relevant store state.
   Retain ordered inputs and original keys for each range. Include every current declaration on repeat
   syncs. Never generate a retirement because an entry disappeared from this host's input.
4. **Publishers.** Upsert the publisher range. Zip accepted keys with returned IDs, including
   [unchanged parents](#existing-publishers-and-new-sources). No fallback query for absent or rejected parents.
5. **Sources.** Build each source with that verified publisher ID and key. Fail on a missing accepted parent
   or immutable mismatch. Replace the successful `Conflicts` path with a failure. Build the corresponding
   accepted source ID map, including unchanged sources. Pass only actual inserts in `AddedContentSourceIds`.
6. **Categories.** Resolve bindings through the accepted source map. Supply every routed member, including
   retired members. Check the CLR type and external enum against the configured source key during
   [input validation](#processing-rules). Verify the stored source ID and key during database preflight.
   A supplied unmapped row fails validation. No binding and no category input means no write.
7. **Settings.** Seed defaults only for inserted sources. Preserve existing operator settings. Proposed
   [hook check][settings] — verify settings for all accepted source IDs in one query. If a previously stored
   source lacks settings, fail for repair. A probe found that sync currently succeeds with the settings missing.
   The hook receives only `AddedContentSourceIds` today, so add the accepted source IDs to the summary it reads.
8. **Completion.** Commit only after all stages pass. Publish totals and eligible source IDs after commit.
   On failure, stop and discard every provisional success. The coordinator returns one operation failure.
   [API startup][host] throws and setup exits nonzero. Do not proceed to pipeline provisioning.

---

## PostgreSQL execution (ChatGPT review, 2026-12-15)

### Atomic writes

Use two commands in one [NpgsqlBatch](https://www.npgsql.org/doc/basic-usage.html#batching) with error barriers off.
SCFD submits the entire eligible range in one batch per repository call. Command 1 writes the changes.
Command 2 reads every eligible key. Use the same connection and `READ COMMITTED` transaction for both.
Locks, preflight, settings and commit are separate. A PostgreSQL 19 probe swapped 5,000 category routes
in a single write command. The shared SDK writer may group larger workloads separately.

1. Apply the [processing rules](#processing-rules) first. Build every array from the same ordered
   set of valid inputs. Carry the map from SQL ordinality back to the original zero-based input index.
2. Command 1 uses `UNNEST` and `INSERT … ON CONFLICT (…) DO UPDATE … WHERE … IS DISTINCT FROM …`.
   Require matching immutable identity. Compare only mutable columns. Skip unchanged rows, including their
   audit timestamps.
   Return each changed key with `OLD.id IS NULL AS is_inserted` using a non-null primary key. Avoid `xmax`.
3. Command 2 joins **all eligible** input keys `WITH ORDINALITY` to stored rows. Return the actual ID in
   ordinal order and verify immutable identity and final mutable values. Use internal equality flags if needed.
   Match command 1 by key. Only a verified match with no action is `Unchanged`.
   Missing, duplicate, unexpected or inconsistent rows fail the range.
4. Merge both results and validation errors by original input position. With no valid rows, issue no SQL.

The publisher pair below matches the repository. It first ran on PostgreSQL 19.0 with the former `is_registered`
column, where a replay with new candidate IDs returned the stored IDs and left the unchanged row's `updated_at`
alone. Sources add the immutable columns to the `WHERE`, as
`(stored.content_publisher_id, …) = (EXCLUDED.content_publisher_id, …)`. A source moved to another publisher then
returned no row. Bind the two enum columns as arrays of the mapped CLR enums and the URL as `AbsoluteUri`.

```sql
INSERT INTO scfd.content_publishers AS stored
    (id, key, name, description, logo_file_id, created_at, updated_at)
SELECT i.id, i.key, i.name, i.description, i.logo_file_id, @now, @now
FROM unnest(@ids, @keys, @names, @descriptions, @logos)
    WITH ORDINALITY AS i (id, key, name, description, logo_file_id, position)
ORDER BY i.position
ON CONFLICT (key) DO UPDATE
SET name = EXCLUDED.name, description = EXCLUDED.description, logo_file_id = EXCLUDED.logo_file_id,
    updated_at = EXCLUDED.updated_at
WHERE (stored.name, stored.description, stored.logo_file_id)
    IS DISTINCT FROM (EXCLUDED.name, EXCLUDED.description, EXCLUDED.logo_file_id)
RETURNING stored.key, OLD.id IS NULL AS is_inserted;

SELECT i.position - 1 AS sent_index, s.id,
    (s.name, s.description, s.logo_file_id)
        IS NOT DISTINCT FROM (i.name, i.description, i.logo_file_id) AS is_current
FROM unnest(@keys, @names, @descriptions, @logos)
    WITH ORDINALITY AS i (key, name, description, logo_file_id, position)
LEFT JOIN scfd.content_publishers s ON s.key = i.key
ORDER BY i.position;
```

The names are for reading: bind positional parameters, as the shared writer does. `sent_index` counts the rows
sent to SQL. Map it back through the valid indices when validation removed any.

| Target | Conflict columns | Independent rule |
|---|---|---|
| Publisher | `(key)` | The key is a standalone unique index. Infer it by column. Names also have a unique `lower(name)` index. |
| Source | `(key)` | Address uniqueness and the publisher foreign key still apply. |
| Category | `(content_source_key, external_key)` | Migration 087 keeps member identity immediate. Migration 091 defers route uniqueness. |

[PostgreSQL INSERT](https://www.postgresql.org/docs/19/sql-insert.html) locks conflicts even when the update predicate
skips the row. Keep the transaction open through the read. A join in the same writing CTE uses its old snapshot.
An identical concurrent insert can leave a missing ID. A concurrent update can return a stale entity even with a
correct ID. A [second statement](https://www.postgresql.org/docs/19/transaction-iso.html) sees a fresh snapshot.
Higher isolation may require a retry by the transaction owner. PostgreSQL 19's `DO SELECT` is useful for
insert-or-get. It cannot also perform the conditional update.

### Independent writes

- Use `WriteProcessingMethod = PerItem` only for independent inputs. Send bounded groups of single-item commands through
  [error barriers](https://www.npgsql.org/doc/api/Npgsql.NpgsqlBatch.html#Npgsql_NpgsqlBatch_EnableErrorBarriers).
  Each command commits independently. Reject caller-owned and ambient transactions before executing.
- Enable `Include Failed Batched Command` on the dedicated data source. Match each reported command by reference
  to its original position. Handle single and aggregated errors. Only explicitly recognized, item-specific
  violations qualify. Counts report affected rows and cannot establish commit or the precise upsert action.
- Propagate unknown, mixed, infrastructure, transaction and cancellation failures. Already committed writes may
  remain, including later commands in the same group. Reconcile an uncertain outcome before retrying.
- SCFD publishers, sources and categories support atomic database writes only. Throw `NotSupportedException`
  for `WriteProcessingMethod = PerItem` before validation, enumeration or I/O, including on an empty range.
  Keep the independent validation choice separate. The sync never opts into partial database writes.

### Binding the options

Read `IRangeWriteOptions.WriteProcessingMethod` separately from `IRangeValidationOptions.ValidationProcessingMethod`.
Both default to `RangeProcessingMethod.Atomic`. Check both values at entry. The example selects a low-level
writer for validated inputs. Its counts cannot supply `UpsertOutcomeModel`. Keep the original positions.

```csharp
return options.WriteProcessingMethod switch
{
    RangeProcessingMethod.Atomic => writer.WriteRangeAsync(items, sql, bind, ct),
    RangeProcessingMethod.PerItem => writer.WritePerItemRangeAsync(items, sql, bind, mapFailure, ct),
    _ => throw new ArgumentOutOfRangeException(nameof(options))
};
```

For a future independent upsert, prove the action and stored value within the same independent unit per item.
Do not split one item's write and readback across error barriers. Keep that mode unsupported for upserts
until both projections can distinguish inserts, updates and unchanged rows reliably.

The three SCFD repositories will check the option at entry and run the set-based atomic path in the sync's
transaction. An unsupported choice must fail even when the input is empty or accessing its count would throw.

```csharp
if (!Enum.IsDefined(options.ValidationProcessingMethod))
    throw new ArgumentOutOfRangeException(nameof(options));

switch (options.WriteProcessingMethod)
{
    case RangeProcessingMethod.Atomic:
        break;
    case RangeProcessingMethod.PerItem:
        throw new NotSupportedException("This repository requires an atomic database write.");
    default:
        throw new ArgumentOutOfRangeException(nameof(options));
}
```

### Failure attribution

| Evidence | Scope |
|---|---|
| Validator or explicit SQL rejection with an input position | Return that item's typed error. |
| One isolated command with a recognized immediate violation and exact command identity | Return that item's error in independent mode. |
| One multi-row command fails a check, unique constraint or foreign key | Fail the atomic range. PostgreSQL supplies no input ordinal. |
| `Afisha` and `AFISHA` collide, or several sources share one missing publisher | A normalized value or a constraint name cannot identify a unique input. |
| Two inputs target the same conflict key | Reject the duplicate group before SQL. Do not assign `21000` to an arbitrary row. |
| Route swap or transfer violates final uniqueness | Fail the owning transaction at commit. Preserve legitimate temporary duplicates. |
| Deadlock, serialization failure, connection loss or cancellation | Propagate to the owner. Never infer an item failure from missing output. |

Use [structured fields](https://www.postgresql.org/docs/19/protocol-error-fields.html) such as SQLSTATE, schema, table
and constraint. Never parse localized text, `Detail`, SQL character positions or a row count to reconstruct the input.
[Deferred checks](https://www.postgresql.org/docs/19/sql-set-constraints.html) can reject a transaction after
`RETURNING` succeeded. Only the owner of the final commit can report committed totals. For independent commands,
report only proven outcomes if a later group fails. A connection lost during commit can leave the result unknown.

### Verification

#### Implementation results (2026-12-18)

A clean copy of `ad6e9d1d` builds with no warning or error. Each project ran in full, without a filter. No test was skipped.

| Project | Passed | Failed |
|---|---|---|
| `Scfd.Tests.Unit` | 1357 | 0 |
| `Scfd.Tests.Integration` | 499 | 0 |
| `Scfd.Tests.Architecture` | 21 | 0 |
| `Scfd.Tests.Conformance` | 338 | 0 |
| `Scfd.Tests.Migrations` | 75 | 0 |
| `Scfd.Tests.E2E` | 146 | 0 |
| `ScfdAdapters.Tests.Unit` | 864 | 0 |
| `ScfdAdapters.Tests.Integration` | 52 | 0 |
| `ScfdSources.Tests.E2E` | 376 | 19 |
| The 14 staged SDK, ECA and collection projects | 1085 | 0 |

- The 19 failures predate the range upserts (33 failed then). Their causes are in the
  [ripple pass](v0.4.md#iteration-22--scfd-store-repositories-and-sync).
- Two independent reviews compared the code with this spec. They found one defect: `sources catalog on` ran without the
  sync and refused a source whose package was loaded. `ad6e9d1d` fixes it and adds the missing
  [integration checks](#integration-checks-before-switching-sync-proposed).
- `pipelines run` and `sources catalog on` run the sync first, like the two setup verbs. A fresh process has an empty
  eligible set and would otherwise refuse every source.

**2026-12-16 baseline.** The focused run passed 15 data contract tests, 20 shared writer integration tests,
34 SCFD content package unit tests and 7 SCFD sync integration tests. None were skipped. They exercise the
staged contract and the current services. The old retirement tests still pass. The new repository writes
and host eligibility rules require the [acceptance tests](#integration-checks-before-switching-sync-proposed).

Disposable PostgreSQL 18.6 and 19.0 probes reproduced both CTE races. The two-command design returned the winning
ID and current stored entity in all four projection × race cases on each version. A repeat left three valid rows
unchanged and retained the fourth input's validation error. A deferred duplicate returned two IDs and persisted zero.
On PostgreSQL 19, three commands with a middle check violation persisted only the first and third with barriers
outside a transaction. The default batch and the explicit transaction persisted zero.

---

## Design points

### 1. Failure handling (decided 2026-12-15)

#### Processing rules

1. Check option support before reading the list. An `IEnumerable<TEntity>` caller can materialize once at the
   boundary. The repository accepts an `IReadOnlyList<TEntity>` so both projections use the same indexed input.
   Callers must keep the list and rows stable until completion. Build SQL arrays from validated values only.
2. The [SCFD collection validator][validator] runs the row validator for each non-null item and reports
   missing items at their original indices. For categories, also run the repository's existing
   [`Maps` check][mapped] in this pass. The registered closed CLR type must match the supplied source key.
   Pass the predicate into the category overload. Keep the EF mapping and the validator in `Scfd.Module`.
   A mismatch is `Validation(index, error)`. It needs no database query.
3. Check duplicate IDs and conflict keys across the **original** list, including rows already in error.
   Reject every occurrence of a repeated nonempty candidate ID or key. Publishers and sources use their
   keys. Categories use the source key and persisted snake_case external member. Merge mapping, field
   and duplicate errors into one diagnostic per affected input. Only now compute eligible indices.
4. Atomic validation with any error stops before SQL. Per-item validation retains all errors and passes
   only eligible indices to the next stage. No eligible items means no SQL. For example, if only the
   category mapping at index 1 fails in `[A, B, C]`, per-item validation sends indices 0 and 2. If B also
   shares A's key, both fail and only index 2 is eligible.
5. Check stored identities and secondary uniqueness in the repository under the transaction lock before
   the first write. The repository reads these rows itself because its contract carries no plan. Verify the
   source ID and key in this step. A [persistence conflict](#ownership-checks) fails the atomic range
   even with per-item validation.

| Validation | Write | When validation rejects an input | When a recognized constraint fails |
|---|---|---|---|
| `Atomic` | `Atomic` | Fail the range before SQL | Roll back the range |
| `Atomic` | `PerItem` | Fail the range before SQL | Keep independently committed items |
| `PerItem` | `Atomic` | Write only valid items together | Roll back that set and keep earlier rejections |
| `PerItem` | `PerItem` | Write only valid items independently | Keep earlier rejections and exact write failures |

SCFD accepts only `Atomic` database writes. The shared writer also supports independent writes. Both stages
default to `Atomic`. Reject invalid options and unsupported modes even when the input is empty.

Before implementing, update the WoD repository and validation rules to describe the explicit per-item exception
to the atomic guard and the typed range result. Keep existing single-item contracts intact.

#### Reusable validation design (proposal)

The [draft][validator] has three domain overloads and one shared pass. Extract the reusable work into the
SDK runtime under `Data/Validation` once all three repositories use it. Keep Data.Abstractions independent
of concrete validators and provider code.

| SDK runtime | SCFD adapter |
|---|---|
| Walk an indexed list, observe cancellation, handle null items and invoke the supplied row validator once. | Supply the publisher, source or category entity validator. Reject unsupported write modes before inspecting the list. |
| Group repeated values across the entire input using supplied selectors and equality. Mark the first occurrence too. | Choose candidate IDs to check, skip empty IDs already reported by the entity validator and define each conflict key, including composite category keys. |
| Merge field errors by original index, retain all indexed failures and return eligible indices in order for the validation policy. | Supply field names and domain errors. Keep SQL preflight, parent resolution, database collation and transactions outside this helper. |

Use a second, synthetic entity with a non-Guid ID and a composite key to prove the shared logic. Check cancellation,
interleaved duplicates, multiple errors on the same row and a repeated key whose first item is otherwise invalid.
Keep the concrete helper local while the API is under review.

### 2. Choosing the stored value

**IDs only in SCFD (developer 2026-12-16).** Keep both possible result types in the staged SDK contract.
The repository fixes `TStored` at compile time. There is one method, `UpsertRangeAsync`, with the same action,
ordering and failures in either case. Never expose a projection option or a throwing entity stub.

| Contract | Status | Consumer |
|---|---|---|
| `IUpsertRangeRepository<ContentPublisherEntity, Guid>` | Implement first | Build the publisher key → stored ID map for sources. |
| `IUpsertRangeRepository<ContentSourceEntity, Guid>` | Implement second | Build the source key → stored ID map for categories and pass inserted IDs to settings. |
| `IUpsertRangeRepository<ContentSourceCategoryEntity, Guid>` | Implement third | Count actions and retain category row IDs. |
| `IUpsertRangeRepository<TEntity, TEntity>` | Contract and signature tests only | A future caller needing the stored row. No SCFD implementation now. |

The actual identifier stays on `IReadRepository<TEntity, TId>`, which checks `IEntityWithId<TId>`.
The write contract uses `IEntity` and a non-null stored value. It cannot restrict `TStored` to the entity or
its identifier by itself. Test the three concrete pairings when adding them to the repository interfaces.
If one repository later offers both projections, use the WoD `Returning` qualifier on the alternate method.
C# rejected overloads differing only in return type (`CS0111`). Existing read pairs in Identity and AI
add information to a read. They do not require two methods for a single write projection.

#### Existing publishers and new sources

1. Include the publisher even on an unchanged replay. The conditional upsert writes zero rows for it.
   Its key is absent from the rows command 1 returns. The second command reads **every eligible key** in the transaction.
2. Check immutable identity and equality of the requested fields. A matching unchanged publisher
   returns `UpsertOutcomeModel<Guid> { ActionType = Unchanged, StoredValue = existingId }`. Neither its
   timestamp nor its ID changes. A missing or mismatching row fails the range.
3. Zip the validated results to the original keys. Use the actual stored ID and key for the new source's
   composite foreign key. A candidate UUID generated before the conflict is never a fallback. Use the same
   rule when constructing categories. The current [category constructor][category-constructor] reads only
   the source ID and key. Give it the verified pair, or a source copy with its ID replaced by the readback ID.

**Verified on PostgreSQL 19.0.** On a migrated SCFD database with real OLX data, a disposable two-command
`NpgsqlBatch` proposed a different publisher ID. The write returned zero rows. The read returned the old
ID, the timestamp stayed unchanged and a new source insert passed the composite foreign key. Two mixed
ranges each changed one row and returned two ordered IDs, first `[Inserted, Unchanged]` and then
`[Unchanged, Updated]`. The probe rolled back the test data. The production upserts remain to be built.

### 3. Return shape

#### Confirmed success contract

```csharp
public enum UpsertActionType
{
    Inserted,
    Updated,
    Unchanged
}

public sealed record UpsertOutcomeModel<TValue> where TValue : notnull
{
    public required UpsertActionType ActionType { get; init; }
    public required TValue StoredValue { get; init; }
}
```

The entity projection uses `UpsertOutcomeModel<TEntity>`. The SCFD ID projection uses `UpsertOutcomeModel<Guid>`.
A candidate ID is only a proposed insert ID. A conflict can resolve to a different stored ID.

#### Collection and failures

**Decided 2026-12-16.** Use the same failure types for ID and entity results. On an atomic failure return
one failed result containing a nonempty ordered list of causes. Give an index only to a proven input.
The [interface][range] and [failure types][failure] are in `WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract`.

```csharp
public interface IUpsertRangeRepository<TEntity, TStored>
    where TEntity : class, IEntity
    where TStored : notnull
{
    Task<Result<IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
        IReadOnlyList<RangeWriteFailureModel>>> UpsertRangeAsync(
        IReadOnlyList<TEntity> entities,
        UpsertRangeOptions options = default,
        CancellationToken cancellationToken = default);
}
```

| Value | Fields | Meaning |
|---|---|---|
| `UpsertOutcomeModel<TStored>` | `ActionType`, `StoredValue` | One actual stored ID or entity on success. |
| `RangeWriteFailureModel` | `RangeWriteFailureType Type`, `AppError Error` | An unassigned write failure. Base type of all diagnostics in the outer list. |
| [`IndexedRangeWriteFailureModel`][indexed] | Inherited fields and required `int InputIndex` | An identified input. The only failure allowed in a completed item slot. |

- `Validation(index, error)` and `Write(error, index)` produce indexed failures. `Write(error)` produces an
  unindexed failure. Use `Validation` for the input guard and `Write` for a proven persistence conflict,
  including preflight. Preserve the original `ValidationError` with all field errors. Map known constraints
  through the owning catalogue.
- On completion return exactly one result per input, in order. Empty input completes with an empty list.
  Per-item validation can reject everything and return only failed slots. Neither case issues SQL.
  A failed slot carries no entity, ID or action. The caller still has the proposed input at its original index.
- On an expected atomic failure retain every known item issue in input order and append any range-wide cause.
  Discard provisional successes. Never invent errors for healthy rows rolled back with the set.
  Unknown exceptions and cancellation propagate under [failure attribution](#failure-attribution).
- Assemble results with the original input count. Materialize private read-only copies so later changes to
  a working list cannot affect the returned result. An unindexed failure cannot occupy an item slot.

#### Result assembler

**Confirmed (2026-12-17).** Place `UpsertRangeResultFactory` in `to-extract/be/packages/Core/Data/Ranges/`,
namespace `WoD.Sdk.Beta.Be.Data.Ranges`. Reference `WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract` from
that project. Apply the [input index checks](#input-index) to both projections. `Complete` also refuses a failed slot
of a stage its options keep atomic: `Validation` under atomic validation, `Write` under atomic writes.

| Method on `UpsertRangeResultFactory` | Returns |
|---|---|
| `Complete<TStored>(int inputCount, IReadOnlyList<(int InputIndex, UpsertOutcomeModel<TStored> Outcome)> outcomes, IReadOnlyList<IndexedRangeWriteFailureModel> failures, UpsertRangeOptions options = default)` | A completed range with one slot per input |
| `Fail<TStored>(int inputCount, IReadOnlyList<RangeWriteFailureModel> failures)` | A failed range with its ordered, nonempty causes |

#### One failure at the sync boundary

**Confirmed (2026-12-17).** Keep `Result<ContentPackageSyncSummary>` at the host boundary. Map each
expected failure to one internal `ContentPackageSyncError : AppError` with the failing stage, source key
when known and original `RangeWriteFailureModel` list. Keep the typed cause for failures outside a range.
A missing parent may identify a source before a range exists. A deferred commit failure can span ranges.
Neither requires a fabricated index. Keep internal diagnostics out of API metadata and logs. Remove
`Conflicts` from successful summaries. A successful atomic sync has no rejected items.

Inside a caller-owned transaction, each repository success remains provisional. Only the coordinator
can report commitment. Keep diagnostics associated with their originating range. If commit fails, the
coordinator discards the provisional totals and any dependent success results.

#### Input index

`InputIndex` is the zero-based position in the original `IReadOnlyList` supplied to one repository call.
Filtering, grouping, SQL ordinality and chunking preserve that position. Use stored IDs between calls.
Check bounds, uniqueness, slot agreement and ascending order. Merge field errors for the same input.
Reject missing slots, repeated indices, empty failure lists, null errors and undefined failure kinds.

For inputs `[A, B, C, D]`, B has two invalid fields. Only per-item validation may send A, C and D to SQL.
Their original positions remain 0, 2 and 3. Invalid inputs never enter preflight parameters, SQL arrays,
command bindings or readback, regardless of the database mode.

| Scenario | Outer result | Contents |
|---|---|---|
| Atomic validation fails | Failure | `[Validation(1)]` with both fields. No SQL. |
| Valid inputs, unassigned atomic constraint error | Failure | `[Write(error)]`. There is no item index. |
| Per-item validation, then atomic constraint error | Failure | `[Validation(1), Write(error)]`. No successes. |
| Per-item validation, then proven identity conflict at D | Failure | `[Validation(1), Write(error, 3)]`. No successes. |
| Independent inputs, D's command fails | Completion | `[OK(A), Validation(1), OK(C), Write(error, 3)]`. This write mode is outside SCFD. |

A disposable PostgreSQL 19 test moved a conflicting name from position 0 to 2 in one `UNNEST` insert.
Both attempts returned the same `23505` and constraint name without a position. A deferred route conflict
returned two IDs before commit failed and persisted zero rows.

A .NET 11 probe checked the two closed signatures against SDK result and outcome types. It retained
the mixed failure list and grouped field errors. It rejected missing slots, empty failures, duplicate,
negative, out-of-order and out-of-bounds indices. This was an in-memory test of result assembly.

### 4. Unchanged rows (decided)

Compare before writing. An unchanged row reports `Unchanged` and keeps its `UpdatedAt` without an update.

### 5. Columns an upsert writes (decided)

Keep each row's ID, identity and creation time on conflict. Compare only the mutable fields below. Advance
`UpdatedAt` only for an actual change. Keep operator settings out of declaration writes.

| Row | Mutable fields | Additional identity checks |
|---|---|---|
| Publisher | `Name`, `Description`, `LogoFileId` | Match organization key |
| Source | `Name`, `ReadMethod` | Preserve publisher ID and key, platform instance type and URL |
| Category | `Route` | Preserve source ID, source key and the stored `external_key` derived from the member |

Reject an immutable mismatch as a conflict before updating any mutable field. Enforce this in preflight and
in the write's SQL. Command 2 must verify the stored identity before classifying a skipped update as `Unchanged`.
The ID projection can use a SQL equality flag for this check. If the check fails, roll back the write set.
Keep `external_key` even when no callers display it. Matching on `(content_source_key, external_key)` lets
sync change a route without changing the row ID or losing its history.

#### Ownership checks

- **Publisher names.** Allow a rename to an unused name and case changes on the same key. Check all proposed
  names together against each other and their owners at the start of the operation, including rows no loaded
  package declares.
  Use PostgreSQL `lower(name)` with the index's collation in one set query. Reject another key's name even if
  the owner is giving it up in this call. Reject swaps in both input orders. Keep the
  unique index as the final guard against races. Future transfer support is on the WoD Data backlog.
- **Source addresses.** Check the submitted and stored `(platform_instance_type, url)` pairs together,
  using the [stored URL representation][url] and the [address constraint][addresses]. A distinct key
  cannot reuse a stored source's address, even when no loaded package declares that source. The original key keeps
  its own address. Check this separately from duplicate source keys and immutable changes under the same key.
- **Category routes.** Within one source, A moving from `/old` to `/new` and B taking `/old` is a transfer.
  A and B exchanging their routes is a swap. Retirement alone preserves the row and does not release its route.
  [Migration 091][routes] permits temporary duplicates inside one transaction. Routes must be unique at commit.
  Member keys stay immediately unique. Check the final set including untouched and retired rows. If filtering
  removes a required move, fail the dependent write. Never execute dependent moves as independent commands.
- **Immutable identity.** Source A changes its name while source B, under its own stored key, names
  another publisher. This is an identity conflict on B, with no exchange of values.
  A false `DO UPDATE … WHERE` predicate can skip B without raising a SQL error. Check the identity predicate
  again on readback, even for IDs. Return a write failure with B's original index when proven. Undo A as well.

### 6. Match key (decided)

Infer the immediate unique key by column. For publishers, the `key` column stores an `OrganizationKey`.
Apply the [duplicate rule](#processing-rules) before SQL.

### 7. Other constraints (scope decided)

- Follow [failure attribution](#failure-attribution). Map expected constraints to domain errors at the proven scope.
- Unknown database failures propagate. A failed write is never reported as `Unchanged`.

### 8. Concurrency (decided)

Keep `IHasXmin` off the three declaration entities while one authoritative sync controls their mutable fields.
A single deployed instance does not guarantee one writer. The [two-command upsert](#atomic-writes) handles
conflicting inserts and no-op reads. It cannot decide which of two conflicting declarations is authoritative.

- The [coordinator][sync] takes one lock for the whole sync after the unit begins, through Core's generic
  `AcquireTransactionLocksAsync` (developer, 2026-12-22). Hosts on one database sync one after another. This
  replaces the scheduler lock the sync hook took: the three stores have no other writer, and the settings step
  only inserts rows for sources of the same transaction. Keep Files uploads outside. Apply all three ranges under
  the lock, run the settings hook and commit on the same connection and transaction.
- [Advisory locks](https://www.postgresql.org/docs/19/explicit-locking.html#ADVISORY-LOCKS) protect cooperating
  writers only. Route remaining setup writes through sync or serialize their read and write under the same lock.
  [ModuleRegistrationBroker][broker] locks source re-declarations. Its publisher and source insert paths
  still rely on uniqueness checks. Remove those paths in [step 6](#implementation-order-for-claude).
  Keep mixed deployment versions from applying stale declarations.
- Revisit optimistic concurrency for independent editors that submit a previously read version. Reuse
  [`IHasXmin` with PostgreSQL](https://www.npgsql.org/efcore/modeling/concurrency.html) or portable `IVersioned`.
  Compare the caller's original token in the write predicate, including in raw SQL. Surface a version mismatch
  via `ConcurrencyConflictException` outside EF. A freshly loaded token cannot detect a stale edit.

### 9. Execution path (decided)

- Use [atomic writes](#atomic-writes) for SCFD. The SDK also offers [independent writes](#independent-writes).

### 10. Transactions (decided)

- Atomic writes join the caller's unit or own a transaction. Never replay inside a caller's transaction.
- Independent writes own their connection and reject ambient transactions. No automatic replay.
- A repository that owns the transaction starts it before preflight and the first command. Commit only after
  every readback passes. A returned range failure exits the `await using` scope without committing. This
  [rolls the transaction back](https://learn.microsoft.com/en-us/ef/core/saving/transactions) even when
  PostgreSQL would still allow a commit. Preserve earlier indexed rejections, discard all provisional successes.
- In [SCFD sync][sync], use atomic validation and writing. The coordinator owns a single transaction across
  publishers, sources, categories and settings. Propagate a failed result immediately through every layer.
  The coordinator exits without committing on failure. A repository never commits the caller's transaction.
  If a future caller needs to continue after a failed range, require a savepoint before the first command and
  roll back to it before returning failure. SCFD stops the entire operation.
- A stored identity mismatch fails the atomic operation before dependent rows are built. No declaration is skipped
  in a successful summary. Fail startup on a failed sync result, cancellation or exception. No automatic retries.
  A lost commit acknowledgement leaves the outcome unknown.
- Use stored IDs to link children, including after concurrent inserts. Derive counts from returned actions alone:
  `Inserted` is added, `Updated` is updated and `Unchanged` counts nothing. Publish
  [counts](#registration-and-counts) only after commit.

### 11. Tracking and audit timestamps (decided)

SCFD returns stored IDs. Do not attach the proposed entity or reuse a tracked copy after raw SQL.
A future entity-returning range should return detached stored snapshots. Core's existing single-row
EF methods can still return tracked entities.

Use a clean scoped context with no pending or tracked rows for the affected keys. Read stored rows without tracking.
Throw `InvalidOperationException` on pending changes before the first command, as the current update path does.
Never clear unrelated tracked work. [SaveChanges interceptors](https://learn.microsoft.com/en-us/ef/core/logging-events-diagnostics/interceptors#savechanges-interception)
apply when EF saves tracked changes, including batched updates. A direct `NpgsqlBatch` bypasses that call.
The repository samples `IUtcClock.UtcNow` once per logical range and binds the same value in every command.
Set both timestamps on insert, preserve `CreatedAt` on update and advance `UpdatedAt` only on an owned change.
On a no-op preserve both. Return database values at stored precision, without mutating the input objects.

### 12. Placement

#### Confirmed destination and extraction timing

1. Keep the interface, options, both failure types, `UpsertActionType` and `UpsertOutcomeModel<TValue>` in
   `WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract` under `to-extract/be/packages/Data.Abstractions/`. Use
   published `Data.Abstractions` for `IEntity` and staged kernel `RangeProcessingMethod`. Keep EF Core,
   Npgsql, SCFD policy and the full SDK out of this contract assembly.
2. `Scfd.Module` already references these contracts. When adding the first range interface to
   `Scfd.SourceCollection.Aggregates`, add that same project reference and allow that exact project in
   [CheckSourceCollectionAggregateReferences][targets]. Update its diagnostic and dependency tests.
   Keep ECA independent of storage and keep host dependencies out of aggregates.
3. At extraction, move the shared types into Core's `src/Data/Abstractions/`. Replace EF's `UpsertAction` and
   `UpsertOutcome<TEntity>`. Migrate `Action` to `ActionType` and `Entity` to `StoredValue` in `UpsertAsync`,
   `AddIfAbsentAsync` and `Data.Tests/Tests/UpsertTests.cs`. Preserve the enum ordering. Keep EF's class
   constraint on its methods so the common outcome also works with value-type IDs.
4. Test the single-row helper's current behavior. It reports `Updated` whenever it invokes the update callback.
   Resolve its no-op semantics before sharing the range guarantee. Cover tracked EF rows and stored SCFD IDs.
5. Migrate all consumers, including Wheelhouse's `EfProductManifests.cs` (`saved.Entity`), when upgrading their
   package references. Remove the staged references at that point. Verify both projections and consumers build
   against a single definition of each type.

The [range writer](../../../codebase/scfd.backend-services/to-extract/be/packages/Core/README.md) targets
`WoD.Sdk.Beta.Be` under `Data/Postgres/Ranges`. Its integration suite lives in `Be.Data.Tests.Integration`.
Repositories own SQL, keys, validation and domain errors. The [result assembler](#result-assembler) sits beside
it in the staged runtime. The [shared validation](#reusable-validation-design-proposal) joins them at extraction.
Both reference the contracts in one direction. Keep signature tests for both projections in
[`Be.Data.Abstractions.Tests.Unit`][contracts], SCFD policy in [unit tests][policy] and real repositories and
sync in [SCFD integration tests][sync-tests]. Review the reusable conformance kit when extracting the SDK.

### 13. Logging (Iteration 22)

- Emit one repository `Debug` summary across all groups of a completed range. Count `UpsertActionType` values,
  validation rejections and proven item write failures separately. Emit after a local commit or mark the result
  provisional inside a caller's transaction. Suppress per-item events and failed-range summaries here. A nested
  writer must not emit a second summary for the same work.
- The operation owner reports the final sync or import once, after its outcome is known. Use `Information`
  for normal completion and `Warning` for unexpected skips or degradation. Only the owner emits capped item
  events with proven attribution and safe reason codes. Preserve the original range and index.
- Record a terminal failure once at its handling boundary. Distinguish pre-write rejection, confirmed rollback
  and unknown commit outcome. Keep raw exception text, nested exceptions, input and unreviewed metadata out
  of telemetry. Follow the WoD logging convention for event fields, caps and levels.

### Database rehearsal

Before deploying the new startup behavior, restore disposable copies of Haven, Ocharo and BirBir into
isolated databases. Use isolated Files with the corresponding test assets, disable workers and prevent
delivery to real consumers. Keep the original databases and external services untouched.

1. Record IDs, parent links, operator settings, switches and historical row counts. Apply migrations,
   including [089's key rewrites][addresses]. Check that canonical keys reuse the expected rows.
2. Start twice with the same registrations. Verify no duplicate identities, no changes to absent sources
   and no second-run writes to declaration rows. Check the eligible pipeline set and retained settings.
3. Exercise a conflicting source identity and a Files outage separately. Both must prevent readiness and
   provisioning. Verify rollback of earlier database writes for the conflict and no sync writes for the
   outage. Record results per copy. The earlier migration-only rehearsal does not cover these checks.

#### Rehearsal results (2026-12-17)

The real service host started in process from `8141cf75` over PostgreSQL 19 copies at migration 39, workers off, outbound
HTTP blocked and one in-memory Files store per lane. The 037 checksum and missing logos at 085 stopped the original
upgrade. The later checks used test copies with 037 restored and `scfd.source_groups.logo_file_id` added and filled
before migration ([tasks](v0.4.md#iteration-22--scfd-store-repositories-and-sync)).

| Check | Haven | Ocharo | BirBir |
|---|---|---|---|
| As shipped | stops at 037 | stops at 037 | stops at 037 |
| With 037 restored | stops at 085 | stops at 085 | stops at 085 |
| Migrations 040-091 | 68.7 s | 0.6 s | 0.3 s |
| Sync step | about 0.3 s | about 0.3 s | about 0.3 s |
| Publisher and source ids kept | 4 and 4 | 4 and 5 | 1 and 2 |
| Matched package | OLX | Afisha | none |
| Inserted package | Afisha | OLX | OLX, Afisha |
| Second start | no row, `xmin` or write counter changed | same | same |
| Eligible set | the two packaged sources | same | same |
| Conflicting source identity | startup throws, rows unchanged | same | same (after the first start) |
| Files outage | startup throws, rows unchanged | same, one logo uploaded first | same (after the first start) |

- Source settings, schedules, switches, runs, posts and subscriptions are unchanged on every lane, apart from the changes the
  migrations document and the additions above.
- A matched source's `read_method` changes from sitemap to page, as its package declares.
- Every start makes two Files lookups. A Files outage therefore stops every restart, with no retry.
- Not covered: the scheduler, claimer and manual start against the copies (the integration tests cover them), a real Files
  service and a deployed host that verifies instead of migrating.

#### Synthetic upgrade (2026-12-18)

The [offline procedure](../../../deployment/deployment.md#upgrade-a-legacy-database) ran on isolated PostgreSQL 19
with the original migrations 001–039 from `bda67e10`, eight synthetic legacy publishers and workers disabled.
`Files.Api` ran from `34481a8` over SQLite. No lane data or Wheelhouse deployment was involved.

- The SDK repaired the known 037 checksum only with `--repair-037`. Preparation stopped at 084, filled eight
  logo references and filled zero on repeat. Publisher IDs stayed unchanged through `migrate apply` and
  `migrate check` at 091.
- Different deployment environments caused the AI schema ownership check to refuse startup. With
  `DEPLOY_ENVIRONMENT=dev` throughout, the host verified the store and started healthy twice. IDs and `xmin`
  stayed unchanged on restart across 8 publishers, 2 sources, 2 settings rows, 917 categories and 3 pipelines.

#### Guarded upgrade on restored copies (2026-12-18)

Read-only `pg_dump` streams from `rehearsal_{haven,ocharo,birbir}_base` on `scfd-rehearsal-pg19` restored each
039 database into its own disposable PostgreSQL 19.0 instance. Each restore used the same SCFD CLI, a separate
real `Files.Api` with SQLite, matching `DEPLOY_ENVIRONMENT=local` and disabled workers.

| Restore | Logos filled at 084 | Prepare including Files | Apply to 091 | Scheduled pipelines without a package |
|---|---:|---:|---:|---:|
| Haven | 4 | 66.23 s | 1.27 s | 2 (HATA and Joymee) |
| Ocharo | 4 | 1.33 s | 0.50 s | 0 |
| BirBir | 1 | 1.37 s | 0.63 s | 0 |

Every restore refused preparation without `--repair-037`. With consent the SDK audited only the 037 repair.
Repeating preparation at 084 changed nothing. Ordinary `migrate apply` and `migrate check` passed through 091,
where preparation was a no-op. The host started healthy twice in verification mode. IDs and `xmin` stayed
stable across both starts for publishers, sources, settings, categories and pipelines.

The upgrade preserved publisher and source IDs and their parent links, all existing pipeline, schedule and
subscription IDs and the counts of posts, events and revisions.

A repeat on three fresh restores confirmed that existing source settings, schedules, catalog switches and
subscriptions kept their values. The comparison normalized switch keys for migration 089 and allowed new rows.
After two healthy starts per restore, disabling Files caused each warm restart to fail without changing
registrations or controls.

Haven grew from 1975 MB to 3372 MB after apply. This observation does not establish disk savings against the
earlier 4.7 GB result. Migration 070 took 42.798 s. Sampling `pg_locks` about every 0.28 s during preparation
showed `AccessExclusiveLock` on posts for 65.1 s and on runs and pipelines for 65.4 s.

Separately, 75 migration tests and 75 targeted startup and verb E2E tests passed with no skips. The latter
included eight upgrade tests. The rehearsal covered neither a full stack start nor a Wheelhouse deployment.

### Integration checks before switching sync (proposed)

- Test ID writes over mixed inserts, changes and repeats. Verify order, actual IDs, untouched inputs and
  audit times. Repeat with a new candidate publisher ID and a new source. Verify the stored parent ID passes
  the composite foreign key, then reuse an unchanged source for a new category. Test entity signatures only.
- Cover all four paths in the [processing rules](#processing-rules) where supported. Check empty and all-invalid
  ranges, duplicate keys across the range, filtered ordinals, mixed failures and SCFD's pre-enumeration guard.
  Observe bound values for preflight, writes and readback. No invalid row may reach any of them.
- Test an unmapped category alone, between valid rows and in a duplicate group. Verify atomic rejection,
  per-item filtering, exact input positions and one diagnostic containing all applicable errors.
- Replace the retirement-on-absence [sync tests][planners] and the Afisha case in
  [ContentPackageSyncTests][sync-tests]. Remove OLX on a separate restart. Compare every category row
  directly in PostgreSQL while the enum mapping is absent. Check IDs, routes, timestamps and settings
  on return: an unchanged declaration that returns writes nothing and counts nothing.
- Reuse an existing publisher by key. Reject a declaration with zero or multiple publishers, two distinct
  claims to one publisher in either order, foreign sources and foreign category bindings. Verify an
  isolated source referencing another publisher fails even when the publisher's row exists. Check before
  Files and writes. Keep the cross-package ECA test green.
- Test [owner isolation][ownership], no packages and two hosts with different package sets. Check a manual
  start, queued work and an expired lease for an absent source. Put 100 absent schedules before one eligible
  schedule and verify the eligible one runs on the first pass.
- Verify logo reuse, changed content and confirmed missing files. A transient lookup error must stop startup
  without attempting an upload. Test upload failure separately. Both failures must precede sync writes.
- Run the complete startup path with an absent, stamped source and no catalog record. Keep the switch
  absent and verify no passive pipeline or stage was created. Repeat with an existing operator switch.
  Update the [catalog test][catalog-test] that expects a global off record for an unoffered key. Verify
  a different host can still collect and both empty and partial hosts leave absent data unchanged.
- Run two syncs against one database. Verify the second reads committed rows. Race the setup path against
  sync, verify one identity per key and preserve operator settings. Include only stored IDs from `Inserted`
  in `AddedContentSourceIds`. Include unchanged parents in the input and verify settings for existing sources.
  Use an existing ID after a concurrent insert only when the stored identity matches.
- Reproduce the [startup cases](#startup-failure-path) with unchanged sources except for one conflict.
  Verify rollback of publisher changes, untouched categories and settings, stable membership, no pipeline
  writes and one failure event. Check missing parents and a missing source for a category binding.
  Test a returned failure separately from an exception through API startup and both setup verbs.
- Verify the [single failure](#one-failure-at-the-sync-boundary) retains multiple field errors and
  input positions. Reject empty failure lists, missing slots, duplicate or out-of-bounds positions, mismatched
  slot indices and provisional successes after rollback. Cover a commit failure without a single responsible row.
- Force a deferred category failure at commit. Verify all three ranges roll back, earlier validation details
  survive where applicable, and telemetry reports no committed writes or fabricated item blame.
- Exercise an unused publisher rename, case-only rename, a holder no package declares, swap, release and transfer,
  and duplicate submitted names in both orders. Include a competing writer.
- Exercise two source keys claiming the same address, an owner no package declares and that owner's return.
  Verify the conflict is caught before a write and the final constraint still covers a concurrent claim.
- Write A, then skip B on an immutable mismatch in the same range. Assert zero committed changes both
  locally and with SCFD's coordinator. Exercise failure returned without an exception.

[ownership]: #registry-ownership
[eligible]: ../../../codebase/scfd.backend-services/packages/Module/Sources/Services/EligibleContentSources.cs
[olx-pin]: ../../../codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/OlxContentPackageTests.cs
[afisha-pin]: ../../../codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/AfishaContentPackageTests.cs
[package-tests]: ../../../codebase/scfd.backend-services/tests/ScfdAdapters.Tests.Unit/Declarations/ContentPackageDeclarationTests.cs
[summary]: ../../../codebase/scfd.backend-services/packages/Module/ContentPackages/Models/ContentPackageSyncSummary.cs
[scheduler]: ../../../codebase/scfd.backend-services/packages/Module/Engine/RunScheduler.cs
[claimer]: ../../../codebase/scfd.backend-services/packages/Module/Engine/WorkClaimer.cs
[queue]: ../../../codebase/scfd.backend-services/packages/Module/Engine/RunPlanner.cs
[manual]: ../../../codebase/scfd.backend-services/packages/Module/Engine/ModuleRunBroker.cs
[reconcile]: ../../../codebase/scfd.backend-services/packages/Module/Catalog/ContentSourceCatalogReconciler.cs
[catalog-store]: ../../../codebase/scfd.backend-services/packages/Module/Catalog/PostgresContentSourceCatalogRepository.cs
[catalog-test]: ../../../codebase/scfd.backend-services/tests/Scfd.Tests.Integration/Catalog/ContentSourceCatalogBrokerTests.cs
[sections]: ../../../codebase/scfd.backend-services/packages/Module/Registration/ContentSourceSectionRegistration.cs
[seed]: ../../../codebase/scfd.backend-services/service/Scfd.Api/Configurations/PipelineStageConfiguration.cs
[planners]: ../../../codebase/scfd.backend-services/tests/Scfd.Tests.Unit/ContentPackages
[catalog]: ../../../development/source-catalog.md#publisher-registry-convention
[olx]: ../../../codebase/scfd.backend-services/sources/Olx/Declarations/OlxContentPackage.cs
[afisha]: ../../../codebase/scfd.backend-services/sources/Afisha/Declarations/AfishaContentPackage.cs
[registered]: ../../../development/source-catalog.md#registered-sources
[references]: ../../../codebase/scfd.backend-services/to-extract/eca/tests/Eca.Testing.Tests.Unit/ContentPackages/ContentPackageChecksTests.cs
[declaration]: ../../../codebase/scfd.backend-services/to-extract/eca/packages/Abstractions/ContentPackages/Models/ContentPackageDeclaration.cs
[sync-tests]: ../../../codebase/scfd.backend-services/tests/Scfd.Tests.Integration/ContentPackages/ContentPackageSyncTests.cs
[targets]: ../../../codebase/scfd.backend-services/Directory.Build.targets
[category-constructor]: ../../../codebase/scfd.backend-services/packages/SourceCollection.Aggregates/ContentSourceCategories/Entities/ContentSourceCategoryEntity{TExternal}.cs
[indexed]: ../../../codebase/scfd.backend-services/to-extract/be/packages/Data.Abstractions/Models/IndexedRangeWriteFailureModel.cs
[broker]: ../../../codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs
[pin]: ../../../codebase/scfd.backend-services/Directory.Packages.props
[writer]: ../../../codebase/scfd.backend-services/to-extract/be/packages/Core/Data/Postgres/Ranges/PostgresRangeWriter.cs
[mapped]: ../../../codebase/scfd.backend-services/packages/Module/ContentSourceCategories/Repositories/PostgresContentSourceCategoryRepository.cs
[settings]: ../../../codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs
[sync]: ../../../codebase/scfd.backend-services/packages/Module/ContentPackages/Services/ContentPackageSyncService.cs
[source-plan]: ../../../codebase/scfd.backend-services/packages/Module/Sources/Services/ContentSourceSyncService.cs
[category-plan]: ../../../codebase/scfd.backend-services/packages/Module/ContentSourceCategories/Services/ContentSourceCategorySyncService.cs
[contributions]: ../../../codebase/scfd.backend-services/packages/Module/Persistence/ScfdModelContributions.cs
[url]: ../../../codebase/scfd.backend-services/packages/Module/Persistence/Configurations/ContentSourceEntityConfiguration.cs
[addresses]: ../../../codebase/scfd.backend-services/packages/Module/Migrations/089-content-sources/Apply.sql
[models]: ../../../codebase/scfd.backend-services/packages/SourceCollection.Abstractions/README.md
[aggregates]: ../../../codebase/scfd.backend-services/packages/SourceCollection.Aggregates/README.md
[range]: ../../../codebase/scfd.backend-services/to-extract/be/packages/Data.Abstractions/Repositories/IUpsertRangeRepository.cs
[failure]: ../../../codebase/scfd.backend-services/to-extract/be/packages/Data.Abstractions/Models/RangeWriteFailureModel.cs
[options]: ../../../codebase/scfd.backend-services/to-extract/be/packages/Data.Abstractions/Repositories/UpsertRangeOptions.cs
[validator]: ../../../codebase/scfd.backend-services/packages/Module/Validators/ContentUpsertRangeValidator.cs
[checks]: ../../../codebase/scfd.backend-services/to-extract/eca/packages/Testing/ContentPackages/ContentPackageChecks.cs
[key-rule]: ../../../codebase/scfd.backend-services/to-extract/be/packages/Core/Foundation/Validation/Formats/KeyValidationExtensions.cs
[startup]: ../../../codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncStartupExtensions.cs
[host]: ../../../codebase/scfd.backend-services/service/Scfd.Api/Configurations/HostConfiguration.cs
[marketplace]: ../../../codebase/scfd.backend-services/service/Scfd.Api/Marketplace/MarketplaceSetupVerb.cs
[ocharo]: ../../../codebase/scfd.backend-services/service/Scfd.Api/Ocharo/OcharoSetupVerb.cs
[contracts]: ../../../codebase/scfd.backend-services/to-extract/be/tests/Be.Data.Abstractions.Tests.Unit
[policy]: ../../../codebase/scfd.backend-services/tests/Scfd.Tests.Unit/ContentPackages/ContentUpsertRangeValidatorTests.cs
[routes]: ../../../codebase/scfd.backend-services/packages/Module/Migrations/091-category-route-transfers/Apply.sql
