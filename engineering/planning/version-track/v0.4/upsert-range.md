# `UpsertRangeAsync` — range upsert spec

*Last updated: 2026-12-15*

Code links pinned to SCFD [`18f50e4f`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/18f50e4fbaecb64d788c0f09c93dae23f5b41226)
and Core [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07) (`11.0.45-beta`).

A repository write that inserts or updates a range of entities by their unique key and reports what happened to each.
First consumer: the ECA publisher sync; next: sources, categories and the Ocharo and marketplace provisioners.
The range executor is separate from the ECA repositories. The repository upsert API is still under review.

---

## Decided

- validation runs in the repository: each write starts with the entity validator and writes nothing on a guard failure
  (wod-ws `repository.md` § Writes, `validation.md` § Placement, developer 2026-12-11)
- rules that span entities stay in the service: duplicate keys across a package, references that must resolve
  (`ContentPackageChecks`)
- validators live beside their entities in `Aggregates` (moved 2026-12-14)
- the repository never deletes: retire and restore flip `IsRegistered`, and the sync service classifies
  added / updated / retired / restored / unchanged
- outcome with the entity: `UpsertOutcome<TEntity>` = `Action` + stored `Entity` -- the sync needs the stored ids to
  link sources to publishers (developer 2026-12-14)
- no success-only outcome: it costs what an action outcome costs and tells less (developer 2026-12-14)
- repository implementations carry the storage engine in their name, never the access library --
  `PostgresContentPublisherRepository`; one implementation may use EF Core and Dapper together (developer 2026-12-14)

---

## Today

- the sync inserts new publishers in one `CreateRangeAsync`, then updates the rest one `UpdateAsync` each --
  [`ContentPublisherSyncService.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/18f50e4fbaecb64d788c0f09c93dae23f5b41226/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Registration/ContentPublishers/Services/ContentPublisherSyncService.cs#L88-L100)
- Core's `UpsertAsync` is single-row and reports `Updated` even when no value changed --
  [`UpsertExtensions.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/blob/fec927be1c7863d8e37b8394be532a1f0c12dd07/engineering/codebase/wod-sdk-beta-be/src/Data/EntityFrameworkCore/Uniqueness/Extensions/UpsertExtensions.cs#L82-L84)
- `UpsertOutcome<TEntity>` and `UpsertAction` live in Core's `Data.EntityFrameworkCore`; ECA's contracts in
  `Aggregates` cannot reference EF, so a contract that returns them needs them in `Data.Abstractions`
- updates copy every mutable field from a possibly stale copy with no concurrency check --
  [`EfContentRepository.cs`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/blob/18f50e4fbaecb64d788c0f09c93dae23f5b41226/engineering/codebase/scfd.backend-services/to-extract/eca/packages/Persistence/Repositories/EfContentRepository.cs#L113-L138)
  (code-health `B-C1`)
- `content_publishers` holds a second unique index on `lower(name)` that no validator knows (code-health `A-C2`)

---

## PostgreSQL execution (ChatGPT review, 2026-12-15)

### Atomic writes

Use two commands in one [NpgsqlBatch](https://www.npgsql.org/doc/basic-usage.html#batching) with error barriers off.
Both use the same connection and `READ COMMITTED` transaction. This is one round trip for the two commands.
The unit of work owns transaction completion.

1. Materialize once and preserve each original position. Reject duplicate conflict keys before chunking. Validate
   each entity and keep any permitted rejections at their positions. Build all arrays from the same valid inputs.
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

- Use `FailedWrites = PerItem` only for independent inputs. Send bounded groups of single-item commands through
  [error barriers](https://www.npgsql.org/doc/api/Npgsql.NpgsqlBatch.html#Npgsql_NpgsqlBatch_EnableErrorBarriers).
  Each command commits independently. Reject caller-owned and ambient transactions before executing.
- Enable `Include Failed Batched Command` on the dedicated data source. Match each reported command by reference
  to its original position. Handle single and aggregated errors. Only explicitly recognized, item-specific
  violations qualify. Counts report affected rows and cannot establish commit or the precise upsert action.
- Propagate unknown, mixed, infrastructure, transaction and cancellation failures. Already committed writes may
  remain, including later commands in the same group. Reconcile an uncertain outcome before retrying.
- ECA publishers, sources and categories support atomic database writes only. Throw `NotSupportedException`
  for `FailedWrites = PerItem` before validation, enumeration or I/O, including on an empty range.
  Keep the independent validation choice separate. The sync never opts into partial database writes.

### Binding after the option contracts land

Read `IRangeWriteOptions.FailedWrites` separately from `IRangeValidationOptions.InvalidItems`. Both default to
`RangeProcessingMethod.Atomic`. For independent DML the shared adapter dispatches to the tested writer as follows.

```csharp
return (options?.FailedWrites ?? RangeProcessingMethod.Atomic) switch
{
    RangeProcessingMethod.Atomic => writer.WriteRangeAsync(items, sql, bind, ct),
    RangeProcessingMethod.PerItem => writer.WritePerItemRangeAsync(items, sql, bind, mapFailure, ct),
    _ => throw new ArgumentOutOfRangeException(nameof(options))
};
```

The three ECA repositories instead check the option at entry and run the set-based atomic path in the sync's
transaction. An unsupported choice must fail even when the input is empty or its enumerator would throw.

```csharp
switch (options?.FailedWrites ?? RangeProcessingMethod.Atomic)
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

### 1. Failure handling (open)

Two stages can fail: validation before any write, and the database during the write.

| Validation | Database | Meaning |
|---|---|---|
| fail the range | fail the range | atomic: one bad item, nothing written |
| fail the range | skip the item | strict input, tolerant writes |
| skip the item | fail the range | write the valid items atomically |
| skip the item | skip the item | write whatever can be written |

- The table describes the generic policy. The default is `Atomic` for both stages.
- `InvalidItems = PerItem` requires an explicit exception to the repository guard rule. It admits only valid rows.
- Other users include `CreateRangeAsync`, `UpdateRangeAsync`, provisioners and admin imports.

### 2. Outcome without the entity (decided)

- Support both projections. Success carries the action and either the stored entity or its ID.
- Use the same input order, action semantics and failure information in both. No action-only variant.

### 3. Return shape (contract names open)

- A range-level failure replaces provisional successes. Keep all known indexed validation errors.
- A completed range has one result per input, in order. Each is a success with payload or an exact item failure.
- A failure carries neither a fabricated ID nor an entity.

### 4. Unchanged rows (decided)

- compare before writing; an unchanged row reports `Unchanged`, is not written, and keeps its `UpdatedAt`

### 5. Columns an upsert writes (open)

- only the fields the caller owns; `Id`, `Key` and `CreatedAt` never change after insert

### 6. Match key (decided)

- infer the immediate unique key by column (`OrganizationKey` for publishers)
- two items with the same key in one range fail validation

### 7. Other constraints (scope decided)

- Follow [failure attribution](#failure-attribution). Map expected constraints to domain errors at the proven scope.
- Unknown database failures propagate. A failed write is never reported as `Unchanged`.

### 8. Concurrency (lost updates open)

- The [two-command path](#atomic-writes) handles conflicting inserts and no-op reads.
- Lost updates remain separate. No entity carries a concurrency token today (`B-C1`).

### 9. Execution path (decided)

- Use [atomic writes](#atomic-writes) for ECA. The SDK also offers [independent writes](#independent-writes).

### 10. Transactions (decided)

- Atomic writes join the caller's unit or own a transaction. Never replay inside a caller's transaction.
- Independent writes own their connection and reject ambient transactions. No automatic replay.

### 11. Tracking (open)

- returned entities detached, as the repositories' reads are `AsNoTracking`, or tracked

### 12. Placement (outcome contracts open)

- The [range writer](../../../codebase/scfd.backend-services/to-extract/be/packages/Core/README.md) targets
  `WoD.Sdk.Beta.Be` under `Data/Postgres/Ranges`. Its integration suite lives in `Be.Data.Tests.Integration`.
- Keep the PostgreSQL mechanism independent of ECA. Repositories own SQL, keys, validation and domain errors.
- Decide where to place the outcome contracts and conformance kit before extracting them.
