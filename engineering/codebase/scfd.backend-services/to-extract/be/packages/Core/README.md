# PostgreSQL range writes

`WoD.Sdk.Beta.Be.ToExtract` stages the PostgreSQL execution code for the core package's
`src/Data/Postgres/Ranges/`. It has no SCFD, ECA, Dapper or EF dependency.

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
