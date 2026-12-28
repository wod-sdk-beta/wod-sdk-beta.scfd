# Backend SDK additions

`WoD.Sdk.Beta.Be.ToExtract` stages additions to Core. It has no SCFD, ECA, Dapper or EF dependency.

## Key validation

`KeyValidationExtensions` belongs in Core's `src/Foundation/Validation/Formats/`. Import
`WoD.Sdk.Beta.Be.Foundation.Validation.Formats` and call `MustBeKey(maxLength, pattern)` on a FluentValidation
string rule. The key type supplies its length limit and pattern. The rule applies `NotEmpty`, `MaximumLength`
and `Matches` in that order.

## UTC clock

`UtcClock` belongs in Core's `src/Foundation/Time/`. It implements the kernel's `IUtcClock` over a `TimeProvider`.
`UtcNow` is at offset zero and cut down, never rounded, to whole microseconds, so a time stored in a `timestamptz`
reads back equal. `AddUtcClock()` registers it once, over the registered `TimeProvider` or the system one, and keeps
an earlier `IUtcClock`. A test drives it through a fake `TimeProvider`.

## Failure streak

`FailureStreak` belongs in Core's `src/Foundation/Logging/`. One background loop owns one and asks it before each failure
line: the first failure of a streak and each new failure name are due, then each name once a minute. `End()` after a good
pass gives the counts and the duration for one recovery line, or null. It writes no log itself and is not thread-safe.

## PostgreSQL range writes

`PostgresRangeWriter` belongs in Core's `src/Data/Postgres/Ranges/`.

Use one parameterized DML statement per independent input. Bind positional parameters on a fresh command.
Each returned `Result<int>` corresponds to the input at the same position. The number is the affected row count.
Zero is a valid result. The caller owns validation, business keys and interpretation of the count.

- `WriteRangeAsync` owns a transaction across all groups and commits once. A failed command aborts the range.
- `WritePerItemRangeAsync` is for large imports of independent records. It uses one
  [error barrier](https://www.npgsql.org/doc/api/Npgsql.NpgsqlBatch.html#Npgsql_NpgsqlBatch_EnableErrorBarriers)
  per command, with no shared transaction. Configure `Include Failed Batched Command=true` on the data source.
  Supply an explicit mapper for expected immediate violations. Check SQLSTATE and the relevant schema, table,
  column or constraint. Return null for anything unexpected. Keep error detail logging off.
- Both methods open their own connection. Do not call them from a unit that must include these writes.
  Ambient transactions are rejected. Group size bounds commands in flight, not the number of returned results.
- Cancellation, ambiguous attribution, deferred failures and unexpected errors propagate. Independent commands
  may already have committed, including later ones in a submitted group. Reconcile by stable keys before retrying.

The repository owns upsert actions and stored payloads. For a set-based atomic upsert in an existing session, use
the [two-command design](../../../../../../planning/version-track/v0.4/upsert-range.md#atomic-writes).
The integration suite exercises a real server, including multiple failures in one group and transaction boundaries.

## PostgreSQL commands

`NpgsqlConnectionExtensions` belongs in Core's `src/Data/Postgres/Commands/`. On a plain `NpgsqlConnection`, inside an
optional transaction: `Command` builds a command from `(name, value)` pairs, a null value sent as `DBNull`;
`ExecuteAsync` returns the rows changed, `ScalarAsync` the first column of the first row and `ListAsync` every row
through a reader.

## Stored text

`StoredText` belongs in Core's `src/Data/Postgres/Text/`. PostgreSQL stores U+0000 in neither `text` nor `jsonb`:
`Clean` removes it from a string and `CleanJson` removes its escape from a JSON document.

## Store upkeep connection

`StoreUpkeepConnectionFactory` belongs in Core's `src/Data/Postgres/Connections/`. It opens the unpooled connections
that check and migrate a store, with no command timeout.

## Advisory locks

`AdvisoryLockKey`, `AdvisoryLockExtensions` and `AdvisoryLockLease` belong in Core's `src/Data/Postgres/Locks/`.
The server hashes a key's texts (`hashtextextended`, or two `hashtext` parts), so hosts of different versions meet on
one lock. Core's `AcquireTransactionLocksAsync` derives SHA-256 keys instead: the two never name the same lock.

- `AcquireTransactionLockAsync` and `TryAcquireTransactionLockAsync` hold until the transaction ends.
- `AcquireSessionLockAsync` and `TryAcquireSessionLockAsync` return a lease that releases on disposal.
- A wait has no command timeout; the caller's token ends it.
- `TransactionLockSql` and `TryTransactionLockSql` give a constant key's statement for a caller's own batch.

## Range results

`UpsertRangeResultFactory` belongs in Core's `src/Data/Ranges/`. A repository passes its outcomes and failures and gets
the [result](../../../../../../planning/version-track/v0.4/upsert-range.md#result-assembler) of
`IUpsertRangeRepository.UpsertRangeAsync`, for the entity and the ID projection alike.

- `Complete` returns one result per input in input order. `outcomes` and `failures` each ascend strictly by input
  index, may interleave freely, and together cover every index once. No inputs complete with an empty list.
- `Fail` returns a nonempty list: indexed failures in ascending input order, then range-wide failures.
- Both throw `ArgumentException`, `ArgumentOutOfRangeException` or `ArgumentNullException` with the parameter name,
  never a failed result, for a negative count, an index out of bounds, repeated or out of order, a missing slot, an
  empty failure list, an indexed failure after a range-wide one, a null item or error and an undefined kind.
- Both return private read-only copies. Changing the caller's lists afterwards leaves the result untouched.
