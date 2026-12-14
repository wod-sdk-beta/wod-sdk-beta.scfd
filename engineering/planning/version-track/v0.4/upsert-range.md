# `UpsertRangeAsync` — range upsert spec

*Last updated: 2026-12-14*

Code links pinned to SCFD [`18f50e4f`](https://github.com/wod-sdk-beta/wod-sdk-beta.scfd/tree/18f50e4fbaecb64d788c0f09c93dae23f5b41226)
and Core [`fec927be`](https://github.com/wod-sdk-beta/wod-sdk-beta.be/tree/fec927be1c7863d8e37b8394be532a1f0c12dd07) (`11.0.45-beta`).

A repository write that inserts or updates a range of entities by their unique key and reports what happened to each.
First consumer: the ECA publisher sync; next: sources, categories and the Ocharo and marketplace provisioners.
Status: design under iteration with the developer; Claude and ChatGPT analyse gaps here before anything is built.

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

## How SQL reports per-row results

- one statement succeeds or fails whole: PostgreSQL has no per-row status inside a statement
- a failure carries one error: the constraint name and, in `Detail`, usually the offending key
  (`Key (name)=(x) already exists`) -- the failing item is found by that key, or by re-running row by row
- `RETURNING` lists the rows the statement wrote; a row it skipped is absent:
  - `INSERT … ON CONFLICT (key) DO UPDATE … WHERE (t.…) IS DISTINCT FROM (excluded.…)` skips unchanged rows
  - the action per row: `(xmax = 0) AS inserted` with `ON CONFLICT`, or `merge_action()` with `MERGE` (PostgreSQL 17+)
- `ON CONFLICT` is safe against a concurrent insert of the same key; `MERGE` can still raise a unique violation there
- returning the id costs about 16 bytes per row and no extra round trip; v7 ids are generated in the app for inserts,
  and an update returns the matched row's id
- a per-row status (written or failed with its error) exists only on a row-by-row path: one savepoint and one statement
  per row
- EF Core 11 and Npgsql's EF provider 11 have no upsert, merge or `ON CONFLICT` API (checked in the 11.0.0 API docs);
  named SQL runs through EF's `Database.SqlQuery` in the same session, so Dapper is not required

---

## Open points

### 1. Failure handling (open)

Two stages can fail: validation before any write, and the database during the write.

| Validation | Database | Meaning |
|---|---|---|
| fail the range | fail the range | atomic: one bad item, nothing written |
| fail the range | skip the item | strict input, tolerant writes |
| skip the item | fail the range | write the valid items atomically |
| skip the item | skip the item | write whatever can be written |

- all four combinations have a use, so one enum value per combination would need 4 names
- proposal: one enum type used for both stages --

```csharp
public enum RangeFailureMode { FailRange, SkipItem }

public sealed record RangeWriteOptions
{
    public RangeFailureMode OnInvalidItem { get; init; } = RangeFailureMode.FailRange;
    public RangeFailureMode OnFailedWrite { get; init; } = RangeFailureMode.FailRange;
}
```

- alternatives: (a) 2 enum types, one per stage; (b) 1 enum with a value per combination
- passing: an optional `RangeWriteOptions? options = null` parameter, defaulting to atomic; an
  `IRangeProcessingOptions` interface hierarchy only once a second options type needs it
- other users of the same options: `CreateRangeAsync`, `UpdateRangeAsync`, provisioner declarations (Ocharo: 125
  publishers), the category sync (the OLX tree: 917 nodes), admin imports
- clash: `repository.md` says a guard failure writes nothing; `OnInvalidItem = SkipItem` needs that rule to name
  the exception
- cost: `OnFailedWrite = SkipItem` forces the row-by-row path; the one-statement upsert only serves `FailRange`

### 2. Outcome without the entity (open)

- `UpsertOutcome` = `Action` + `Id`: the id is nearly free (see above), so an action-only outcome without the id has no
  cost reason to exist
- a status is needed only when items can be skipped: per item, `Result<UpsertOutcome>` -- success with the action
  and id, or failure with the item's error
- later: a member selector (`row => row.Key`) instead of the fixed `Id`

### 3. Return shape (open)

- atomic mode: `Result<IReadOnlyList<UpsertOutcome<TEntity>>>` -- one failure carries every item's error by index
- skip modes: a range result with one `Result<…>` per item, in input order

### 4. Unchanged rows (open)

- compare before writing; an unchanged row reports `Unchanged`, is not written, and keeps its `UpdatedAt`

### 5. Columns an upsert writes (open)

- only the fields the caller owns; `Id`, `Key` and `CreatedAt` never change after insert

### 6. Match key (open)

- each entity's unique key (`OrganizationKey` for publishers) plus its constraint name
- two items with the same key in one range fail validation

### 7. Other constraints (open)

- a second unique index (`lower(name)`), a foreign key or a check maps to a typed error on the item, never an exception
- unexpected exceptions (a lost connection, a bug) still throw

### 8. Concurrency (open)

- insert races: `ON CONFLICT` absorbs them
- lost updates: no entity carries a concurrency token today (`B-C1`)

### 9. Execution path (open)

- per-row EF through Core's `UpsertAsync`, one SQL statement, or a hybrid: one statement first, row by row only to
  find the failing item

### 10. Transactions (open)

- joins the ambient unit of work; `SkipItem` writes need a savepoint per row; no execution-strategy retry inside a
  caller's transaction

### 11. Tracking (open)

- returned entities detached, as the repositories' reads are `AsNoTracking`, or tracked

### 12. Placement (open)

- Core: the contract and outcome types in `Data.Abstractions`, the PostgreSQL implementation, an in-memory one and a
  conformance kit; or ECA first and Core later
