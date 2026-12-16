# `UpsertRangeAsync` — range upsert spec

*Last updated: 2026-12-16*

Core examples use [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07) (`11.0.45-beta`).

A repository write that inserts or updates a range of entities by their unique key and reports what happened to each.
SCFD's publisher sync is the first consumer, followed by sources and categories. ECA supplies portable
declarations and access models. [SourceCollection.Abstractions][models] holds SCFD's public read models.
[SourceCollection.Aggregates][aggregates] holds the stored model, repository interfaces and entity validators.
`Scfd.Module` supplies the PostgreSQL implementations, EF mappings, transaction, range validation and startup sync.

**Review scope, 2026-12-16.** The [range interface][range], [failure model][failure], [options][options] and
[collection validator][validator] are ready for review. The three repositories in this checkout use their existing
write paths. The shared PostgreSQL writer has its own connection and reports counts. It cannot replace the
two-command upsert inside SCFD's transaction.

### When implementation starts

- [ ] Claude sends the following request to the **ai setup** chat and records the handoff in v0.4.

  > For substantial redesigns, iterate on a design in the active version folder before replacing working code.
  > Separate confirmed decisions from proposals. Walk representative callers, failure cases and ownership
  > boundaries. Test uncertain assumptions with small probes. Agree the contracts, acceptance tests and
  > implementation order, then build from that versioned design. Use SCFD v0.4 range upserts as the example.
- [ ] Add the [audit timestamp rules](#11-tracking-and-audit-timestamps-decided) to WoD's repository convention
  for range writes. Cover EF `SaveChanges`, direct SQL, no-ops and one timestamp across all chunks.

---

## Decided

- The repository validates every item before writing. With atomic validation, any rejection prevents all writes.
  With per-item validation, keep each rejection at its original index and send only valid items to either database
  mode. If none qualify, issue no SQL (developer 2026-12-15). See [processing rules](#processing-rules).
- Registry test projects run [ContentPackageChecks][checks] over the shipped specs, declaration keys, references,
  logo contents and category bindings. Production sync consumes these declarations without running spec validators.
- Repositories validate the **entities** and each entire input range. The sync plan resolves stored parents
  and ownership under the lock. SQL enforces the final identities and constraints. These checks depend on database
  state or on the assembled write set and remain necessary after package tests pass.
- Entity validators live in `Scfd.SourceCollection.Aggregates`. Their [shared key rule][key-rule] comes from
  the staged backend SDK. Keep the draft [SCFD range validator][validator] in `Scfd.Module` during review.
- Both projections accept `IReadOnlyList<TEntity>`. Its count and indexer define the original position of each
  failure. An `ICollection<TEntity>` alone supplies no indexer. Keep the inputs stable for the call.
- the repository never deletes: retire and restore flip `IsRegistered`, and the sync service classifies
  added / updated / retired / restored / unchanged
- Each successful item returns `UpsertOutcomeModel<TValue>` with `ActionType` and `StoredValue`. The action is
  `UpsertActionType`. Use the actual stored entity or its ID, including for unchanged rows (developer 2026-12-15).
- Stage the shared outcome and enum in `WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract`. Migrate Core's existing
  outcome and callers during extraction (developer 2026-12-15). See [placement](#12-placement).
- Use an ordered `IReadOnlyList` for completed ranges. Share one `RangeWriteFailureModel` across validation
  and write failures in repository range operations (developer 2026-12-15).
  See [collection and failures](#collection-and-failures).
- return shape: one method per shape -- the stored entity or only its id -- never an option, since the signature
  changes (wod-ws `repository.md` § Writes, developer 2026-12-15)
- failure handling: one enum `RangeProcessingMethod { Atomic, PerItem }`, read by two contracts --
  `IRangeValidationOptions.ValidationProcessingMethod` and `IRangeWriteOptions.WriteProcessingMethod` (developer
  2026-12-15); the enum lives in Core's kernel `WoD.Sdk.Beta.Be.Abstractions` under `Foundation/Ranges/`, cloned in
  `to-extract/be/packages/Abstractions` until extracted; the contracts' packages are decided later
- options: `UpsertRangeOptions`, a `readonly record struct` implementing `IRepositoryRangeWriteOptions`
  (`: IRangeValidationOptions, IRangeWriteOptions`), `{ get; init; }`, `Default => default`, taken as
  `UpsertRangeOptions options = default` (wod-ws `options.md` § `per-call-options`, developer 2026-12-15); the method
  takes the struct, and the contracts only share the shape across range writes
- SCFD repositories keep the concrete signature and write atomically only: `WriteProcessingMethod = PerItem` throws
  `NotSupportedException`; Core's range writer still supports per-item writes (developer 2026-12-15)
- repository implementations carry the storage engine in their name, never the access library --
  `PostgresContentPublisherRepository`; one implementation may use EF Core and Dapper together (developer 2026-12-14)

---

## Today

- the sync inserts new publishers in one `CreateRangeAsync`, then updates the rest one `UpdateAsync` each --
  [`ContentPublisherSyncService.cs`](../../../codebase/scfd.backend-services/packages/Module/ContentPublishers/Services/ContentPublisherSyncService.cs)
- Core's `UpsertAsync` is single-row and reports `Updated` even when no value changed --
  [`UpsertExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Uniqueness/Extensions/UpsertExtensions.cs#L82-L84)
- Core's `UpsertOutcome<TEntity>` and `UpsertAction` live in `Data.EntityFrameworkCore`.
  Provider-independent contracts belong in `Data.Abstractions`.
- updates copy every mutable field from a possibly stale copy with no concurrency check --
  [`PostgresContentRepository.cs`](../../../codebase/scfd.backend-services/packages/Module/Persistence/Repositories/PostgresContentRepository.cs)
  (code-health `B-C1`)
- `content_publishers` holds a second unique index on `lower(name)` that no validator knows (code-health `A-C2`)

#### Startup failure path

The [source planner][source-plan] records a missing publisher or a change of publisher, platform or URL in
`ContentSourceSyncPlan.Conflicts`. It skips the proposed source write but still counts the key as declared.
The [coordinator][sync] copies those conflicts into a successful summary. The [category planner][category-plan]
looks up the key again and can update categories on the old source. A conflict exists in memory for that run.
There is no stored rejection state. `IsRegistered` records membership and pipeline switches control collection.

Separately, the coordinator can return a failure on an upload, repository or settings operation.
[The startup extension][startup] logs and returns it. [API startup][host], [Marketplace setup][marketplace]
and [Ocharo setup][ocharo] currently discard it. A returned failure does not throw.

**Required for the services pass.** Startup requires a successful commit (developer 2026-12-16).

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

#### Package composition before retirement (proposal)

An empty repository call writes nothing. An empty package set can ask the planner to retire every row.
Before Files or writes, compare the loaded packages to the set the host intends to reconcile. An incomplete
set must stop startup even if it contains some packages. A deliberate removal changes the expected set and
can retire rows. Exercise explicit removal and restoration separately from a missing registration. Keep the
expected set independent of the enumeration being checked. Leave spec validation in the registry tests.

Test the composed packages before any planner calls `DistinctBy`. Each source can bind at most one external
enum and each enum belongs to one source. [ContentPackageChecks.Valid][checks] accepted OLX with two different
enums for the same source in either order. [EF model construction][contributions] already rejected both
orders in the probe. Add the missing check to package tests. Cover both directions within and across
packages. Repeating an identical binding is harmless. Calling `AddOlxContentPackage` twice contributes one
declaration. If two declarations with the same keys reach the composed set, the package tests must fail.

---

## PostgreSQL execution (ChatGPT review, 2026-12-15)

### Atomic writes

Use two commands in one [NpgsqlBatch](https://www.npgsql.org/doc/basic-usage.html#batching) with error barriers off.
Both use the same connection and `READ COMMITTED` transaction. This is one round trip for the two commands.
The transaction owner handles completion. During package sync this is SCFD's coordinator.

1. Apply the [processing rules](#processing-rules) before chunking. Build every array from the same ordered
   set of valid inputs. Carry the map from SQL ordinality back to the original zero-based input index.
2. Command 1 uses `UNNEST` and `INSERT … ON CONFLICT (…) DO UPDATE … WHERE … IS DISTINCT FROM …`.
   Compare only owned mutable columns. Skip unchanged rows, including their audit timestamps.
   Return each changed key with `OLD.id IS NULL AS inserted` using a non-null primary key. Avoid `xmax`.
3. Command 2 joins the input keys `WITH ORDINALITY` to stored rows. Order by ordinality and return the stored ID
   or the full stored entity. Match command 1 by key. A present valid row with no action is `Unchanged` only
   when equality was the sole reason to skip it. Missing, duplicate or unexpected rows fail the range.
4. Merge both results and validation errors by original input position. With no valid rows, issue no SQL.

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
2. The [SCFD collection validator][validator] runs each row validator and indexes the entire input, including
   invalid rows. Reject **every** occurrence of a repeated nonempty candidate ID or conflict key. Publishers and
   sources use their keys. Categories use the source key and persisted snake_case external member. Keep all field
   errors and the original index. A duplicate in a later chunk invalidates the first occurrence too.
3. Atomic validation with any error stops here. Per-item validation retains all errors and passes only eligible
   indices to the next stage. With no eligible items, issue no SQL. The write policy never revives invalid rows.
4. Check stored identities and secondary uniqueness under the transaction lock, before the first write.
   Reuse the sync plan's locked reads when possible. See [ownership checks](#ownership-checks).
   A persistence conflict fails the atomic range even with per-item validation.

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
SDK runtime under `Data/Validation` when implementing the common range guard. Keep Data.Abstractions independent
of concrete validators and provider code.

| SDK runtime | SCFD adapter |
|---|---|
| Walk an indexed list, observe cancellation, handle null items and invoke the supplied row validator once. | Supply the publisher, source or category entity validator. Reject unsupported write modes before inspecting the list. |
| Group repeated values across the entire input using supplied selectors and equality. Mark the first occurrence too. | Choose candidate IDs to check, skip empty IDs already reported by the entity validator and define each conflict key, including composite category keys. |
| Merge field errors by original index, retain all indexed failures and return eligible indices in order for the validation policy. | Supply field names and domain errors. Keep SQL preflight, parent resolution, database collation and transactions outside this helper. |

Use a second, synthetic entity with a non-Guid ID and a composite key to prove the shared logic. Check cancellation,
interleaved duplicates, multiple errors on the same row and a repeated key whose first item is otherwise invalid.
Keep the concrete helper local while the API is under review.

### 2. Outcome without the entity (decided)

- Support both projections. Success carries the action and either the stored entity or its ID.
- Use the same input order, action semantics and failure information in both. No action-only variant.
- The conventional entity projection keeps `UpsertRangeAsync`. Use `UpsertRangeReturningIdsAsync` for stored
  IDs. Both take `UpsertRangeOptions`. The result qualifier describes the payload and makes no promise about
  SQL syntax or the number of queries.

**Naming review, 2026-12-16.** Identity pairs `FindLiveAsync` with `FindLiveWithUserAsync` to add a user to
the session. AI pairs `ResolveAsync` with `ResolveInputAsync` for richer input. Neither is an equivalent write.
Here the ID replaces the entity in `StoredValue`. `ReturningIds` makes that direction explicit. The local WoD
rule for methods differing only in result introduces this spelling for range writes.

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

Use an ordered, materialized `IReadOnlyList` for completed ranges. Keep the backing collection private.
All repository range writes share one failure model. The proposed fields and carrier below remain under review.

#### One failure at the sync boundary (proposal)

Keep `Result<ContentPackageSyncSummary>`. On an expected failure, return one SCFD error derived from
`AppError` with the failed stage and its cause. For a failed range retain the typed diagnostics below.
An atomic failure for `[A, B, C]` with invalid B contains B's field errors at index 1. A and C receive no
individual failure or success. A plan conflict can identify a source by key before any range exists.
A deferred commit failure can span several ranges. Neither needs a fabricated repository index.

Keep the ordered item results in the shared repository where partial completion is supported. A single
error with just one nullable index loses information when two items fail validation, or when validation
and a write fail together. Group all field errors for one input. A successful atomic sync has no conflicts.
Do not copy internal diagnostics to public error metadata or log unreviewed values.

#### Draft signatures and fields

Use the SDK's `Result<TSuccess, TFailure>` at two scopes. The notation below abbreviates the signatures.
It introduces no new result classes.

```text
Item<T>  = Result<UpsertOutcomeModel<T>, RangeWriteFailureModel>
Range<T> = Result<IReadOnlyList<Item<T>>, IReadOnlyList<RangeWriteFailureModel>>

UpsertRangeAsync(...)             -> Task<Range<TEntity>>
UpsertRangeReturningIdsAsync(...) -> Task<Range<TId>>
```

- [IUpsertRangeRepository<TEntity, TId>][range] fixes the entity and its actual key type once
  (`TEntity : class, IEntityWithId<TId>`). A second interface closed over `TEntity, TEntity` would require an
  entity-valued ID. Vary only the outcome's `TValue` between the two methods. Both take
  `IReadOnlyList<TEntity> entities`, `UpsertRangeOptions options = default` and a cancellation token.
- Each `RangeWriteFailureModel` carries `RangeWriteFailureType Type` (`Validation` or `Write`),
  `int? InputIndex` and `AppError Error`. Preserve the original `ValidationError` and all its field errors
  via `AppError`. Use `Write` for recognized constraint violations
  and conflicts detected during persistence. Map these through the owning error catalogue. A field-specific
  uniqueness violation can itself be a `ValidationError`, so the type records where it arose.
  The [factories][failure] take `Validation(int inputIndex, AppError error)` and
  `Write(AppError error, int? inputIndex = null)`. Both reject null errors and negative indices.
- On completion, return exactly one result per input in original order. An item's failure index must match its
  position. Empty input completes with an empty list. If per-item validation rejects everything, return only
  those failures. Neither case issues SQL. Completion alone says nothing about how many items succeeded.
- On an expected atomic failure, return a nonempty list of known problems. Preserve indexed validation errors in
  order, followed by any range error. Discard every provisional success. No failed item carries an action,
  entity or ID. Test the nonempty and index rules explicitly. `IReadOnlyList` alone cannot enforce them.
  [Failure attribution](#failure-attribution) governs unknown outcomes and cancellation.
- Inside a caller's transaction, every success remains provisional. The owner retains indexed rejections
  through commit. A deferred failure there belongs to the transaction, which may span multiple repositories.
  Keep each rejection associated with its originating range. A repository cannot revise an already returned result.

#### Input index

`InputIndex` is the zero-based position in the caller's original sequence, assigned once before validation.
Filtering, grouping and SQL ordering never renumber it. An atomic failure returns only errors, so their
positions in the error list cannot identify the original inputs. Use `null` when no single input is proven.
An index is local to one repository call. Use the stored ID for references between calls.

**Invariant for both projections.** Each completed item occupies exactly one slot. Its error always has that
slot's non-null index. The outer failure list can contain indexed errors and an unindexed failure of the whole
range. Check bounds, uniqueness and slot agreement at assembly time. Never use `-1`, blame all rolled-back
inputs or guess which input failed from the order of returned rows.

A disposable PostgreSQL 19.0 test moved the same conflicting name from index 0 to index 2 in an `UNNEST`
insert. Both runs produced the same `23505` and constraint name with no input ordinal. A separate deferred
route collision returned both members and failed at commit, leaving zero rows. The database remained available.
Preflight can prove many conflicts by joining with ordinality. Final constraints still cover races after that read.

Example with inputs `[A, B, C, D]` and invalid `B`. Per-item validation sends only `[A, C, D]` with original
indices `[0, 2, 3]`. If the database rejects the set, return `[Validation(1), Write(null)]` with both
errors intact. Report zero committed writes. A single multi-row statement cannot establish that `D` caused it.
With independent writes and an identified failing command for `D`, return
`[OK(A), Validation(1), OK(C), Write(3)]`.

A standalone C# probe using Core's typed `Result` and validation types reproduced these two result shapes for
both `Guid` and a sample entity. It retained both field errors on `B` and the separate write error. This check
covered the in-memory contract only.

### 4. Unchanged rows (decided)

Compare before writing. An unchanged row reports `Unchanged` and keeps its `UpdatedAt` without an update.

### 5. Columns an upsert writes (decided)

Keep each row's ID, identity and creation time on conflict. Compare only the mutable fields below. Advance
`UpdatedAt` only for an actual change. Keep operator settings out of declaration writes.

| Row | Mutable fields | Additional identity checks |
|---|---|---|
| Publisher | `Name`, `Description`, `LogoFileId`, `IsRegistered` | Match organization key |
| Source | `Name`, `ReadMethod`, `IsRegistered` | Preserve publisher ID and key, platform instance type and URL |
| Category | `Route` | Preserve source ID, source key and the stored `external_key` derived from the member |

Reject an immutable mismatch as a conflict before updating any mutable field. Enforce this in SQL as well as
in the plan. Command 2 must verify the stored identity before classifying a skipped update as `Unchanged`.
The ID projection can use a SQL equality flag for this check. If the check fails, roll back the write set.
Keep `external_key` even when no callers display it. Matching on `(content_source_key, external_key)` lets
sync change a route without changing the row ID or losing its history.

#### Ownership checks

- **Publisher names.** Allow a rename to an unused name and case changes on the same key. Check all proposed
  names together against each other and their owners at the start of the operation, including retired rows.
  Use PostgreSQL `lower(name)` with the index's collation in one set query. Reject another key's name even if
  the owner is giving it up in this call. Reject swaps in both input orders, including across chunks. Keep the
  unique index as the final guard against races. Future transfer support is on the WoD Data backlog.
- **Source addresses.** Check the submitted and stored `(platform_instance_type, url)` pairs together,
  using the [stored URL representation][url] and the [address constraint][addresses]. A distinct key
  cannot reuse a retired source's address. The original key can restore its own address. Check this
  separately from duplicate source keys and immutable changes under the same key.
- **Category routes.** Within one source, A moving from `/old` to `/new` and B taking `/old` is a transfer.
  A and B exchanging their routes is a swap. Retirement alone preserves the row and does not release its route.
  [Migration 091][routes] permits temporary duplicates inside one transaction. Routes must be unique at commit.
  Member keys stay immediately unique. Check the final set including untouched and retired rows. If filtering
  removes a required move, fail the dependent write. Never execute dependent moves as independent commands.
- **Immutable identity.** Source A changes its name while source B tries to change its publisher under the
  same source key. This is an identity conflict on B, with no exchange of values.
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

- SCFD's [sync hook](../../../codebase/scfd.backend-services/packages/Module/Registration/ScfdContentPackageSyncHook.cs)
  takes the [scheduler lock](../../../codebase/scfd.backend-services/packages/Module/Persistence/AdvisoryLocks.cs)
  after the unit begins. Keep Files uploads outside. Read current rows again under the lock, plan and apply all
  three ranges, run the settings hook and commit on the same connection and transaction.
- [Advisory locks](https://www.postgresql.org/docs/19/explicit-locking.html#ADVISORY-LOCKS) protect cooperating
  writers only. Route remaining setup writes through sync or serialize their read and write under the same lock.
  [ModuleRegistrationBroker][broker] locks source re-declarations. Its publisher and source insert paths
  still rely on uniqueness checks. Remove those paths as planned in Iteration 22.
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
- A repository that owns the transaction starts it before preflight and the first chunk. Commit only after
  every readback passes. A returned range failure exits the `await using` scope without committing. This
  [rolls the transaction back](https://learn.microsoft.com/en-us/ef/core/saving/transactions) even when
  PostgreSQL would still allow a commit. Preserve earlier indexed rejections, discard all provisional successes.
- In [SCFD sync][sync], use atomic validation and writing. The coordinator owns a single transaction across
  publishers, sources, categories and settings. Propagate a failed result immediately through every layer.
  The coordinator exits without committing on failure. A repository never commits the caller's transaction.
  If a future caller needs to continue after a failed range, require a savepoint before the first chunk and
  roll back to it before returning failure. SCFD stops the entire operation.
- The current planner can report skipped declarations in a successful summary. A stored identity mismatch
  must fail the atomic operation before dependent rows are planned. Fail startup on a failed sync result,
  cancellation or exception. No automatic retries. A lost commit acknowledgement leaves the outcome unknown.
- Use stored IDs to link children, including after concurrent inserts. Derive added, changed and unchanged
  counts from returned actions. Use the locked previous registration state and the applied state to distinguish
  retirements and restorations from ordinary updates. Count each transition once. An ID and `Updated` alone
  cannot establish a transition. Publish committed totals only after the final commit succeeds.

### 11. Tracking and audit timestamps (decided)

Return detached stored snapshots for SCFD, consistent with its reads. Do not attach the proposed entity or
return an earlier tracked copy after raw SQL. Keep tracking guarantees local to the method that returns the
outcome. Core's existing single-row EF methods can still return tracked entities.

Use a clean scoped context with no pending or tracked rows for the affected keys. Read plans without tracking.
Never clear unrelated tracked work. [SaveChanges interceptors](https://learn.microsoft.com/en-us/ef/core/logging-events-diagnostics/interceptors#savechanges-interception)
apply when EF saves tracked changes, including batched updates. A direct `NpgsqlBatch` bypasses that call.
The repository samples `TimeProvider.GetUtcNow()` once per logical range and binds the same value across chunks.
Set both timestamps on insert, preserve `CreatedAt` on update and advance `UpdatedAt` only on an owned change.
On a no-op preserve both. Return database values at stored precision, without mutating the input objects.

### 12. Placement

#### Confirmed destination and extraction timing

1. Stage `UpsertActionType` and `UpsertOutcomeModel<TValue>` in `WoD.Sdk.Beta.Be.Data.Abstractions.ToExtract`
   under `to-extract/be/packages/Data.Abstractions/`, with the final Core namespace. After extraction the
   Core data contract package depends only on the BCL and SDK kernel. Keep `RangeProcessingMethod` in the kernel.
2. `Scfd.Module` references the staged data contracts for the draft validator. The draft uses published
   `Data.Abstractions` for `IEntityWithId<TId>` and the staged kernel for the enum. Keep ECA independent of the
   store. Keep EF Core, Npgsql and the full SDK out of the contract assembly.
3. At extraction, move the shared types into Core's `src/Data/Abstractions/`. Replace EF's `UpsertAction` and
   `UpsertOutcome<TEntity>`. Migrate `Action` to `ActionType` and `Entity` to `StoredValue` in `UpsertAsync`,
   `AddIfAbsentAsync` and `Data.Tests/Tests/UpsertTests.cs`. Preserve the enum ordering. Keep EF's class
   constraint on its methods so the common outcome also works with value-type IDs.
4. Test the single-row helper's current behavior. It reports `Updated` whenever it invokes the update callback.
   Resolve its no-op semantics before sharing the range guarantee. Cover tracked EF rows and detached SCFD results.
5. Migrate all consumers, including Wheelhouse's `EfProductManifests.cs` (`saved.Entity`), when upgrading their
   package references. Remove the staged references at that point. Verify both projections and consumers build
   against a single definition of each type.

The [range writer](../../../codebase/scfd.backend-services/to-extract/be/packages/Core/README.md) targets
`WoD.Sdk.Beta.Be` under `Data/Postgres/Ranges`. Its integration suite lives in `Be.Data.Tests.Integration`.
Repositories own SQL, keys, validation and domain errors. Options and failures currently sit with the interface.
Review their final home and the reusable test kit after both projections work. Keep contract tests in
[`Be.Data.Abstractions.Tests.Unit`][contracts] and the SCFD policy tests in [SCFD unit tests][policy].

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

### Integration checks before switching sync (proposed)

- Exercise both projections over mixed inserts, changes and repeats. Verify order, stored IDs, audit times,
  detached values and an unchanged replay. Reject immutable mismatches even if the mutable values match.
- Cover all four paths in the [processing rules](#processing-rules) where supported. Check empty and all-invalid
  ranges, duplicate keys across groups, filtered ordinals, mixed failures and SCFD's pre-enumeration guard.
- Run two syncs against one database. Verify the second plans from committed rows. Race the setup path against
  sync, verify one identity per key and preserve operator settings. Include only stored IDs from `Inserted`
  in `AddedContentSourceIds`. Resolve accepted parents even if unchanged or absent from a changes-only range.
  Use an existing ID after a concurrent insert only when the stored identity matches.
- Reproduce the [startup cases](#startup-failure-path) with an unchanged source plan except for a conflict.
  Verify rollback of publisher changes, untouched categories and settings, stable membership, no pipeline
  writes and one failure event. Check missing and retired parents and a missing source for a category binding.
  Test a returned failure separately from an exception through API startup and both setup verbs.
- Verify the [single failure](#one-failure-at-the-sync-boundary-proposal) retains multiple field errors and
  input positions. Reject empty failure lists, missing slots, duplicate or out-of-bounds positions, mismatched
  slot indices and provisional successes after rollback. Cover a commit failure without a single responsible row.
- Force a deferred category failure at commit. Verify all three ranges roll back, earlier validation details
  survive where applicable, and telemetry reports no committed writes or fabricated item blame.
- Exercise an unused publisher rename, case-only rename, retired holder, swap, release and transfer, and
  duplicate submitted names in both orders. Include a split across chunks and a competing writer.
- Exercise two source keys claiming the same address across chunks, a retired owner and a valid restoration.
  Verify the conflict is caught before a write and the final constraint still covers a concurrent claim.
- Write A, then skip B on an immutable mismatch in the last chunk. Assert zero committed changes for both
  projections with a local transaction and with SCFD's coordinator. Exercise failure returned without an exception.

[broker]: ../../../codebase/scfd.backend-services/packages/Module/Registration/ModuleRegistrationBroker.cs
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
