# Backend SDK additions

`WoD.Sdk.Beta.Be.ToExtract` stages additions to Core. It has no SCFD or ECA dependency. It references the published
`WoD.Sdk.Beta.Be`, the package it joins, for the OAuth2 options, the service host and EF Core.

## Validation rules

`Foundation/Validation/` holds the rules a request or an entity needs beside the library's own: storable text, trimmed length,
names, keys and list bounds, with the helpers that report and read field errors: [validation rules](Foundation/Validation/validation.md).

## Range validation

`UpsertRangeValidator` and `RepeatedIndices()` belong in Core's `src/Data/Ranges/`, beside `UpsertRangeResultFactory`.

- `Validate` runs the row validator over a whole range and adds the error only the caller knows about a row. It reports
  a repeated ID or key at every occurrence, under `Id` or `Key`, and returns the valid positions and the failures in
  input order as a `RangeValidationModel`. An entity names its key through `IHasKey<TKey>`; a key whose text is blank is
  never a repeat.
- `RepeatedIndices()` alone serves any range that takes an ID or a key once.

## Error texts and field errors

`AddErrorTexts(assemblies)`, `AddValidatorTexts()` and `AddLocalizableTexts()` belong in Core's `src/Web/ErrorTranslation/`, `WithText` in
`src/Foundation/Validation/` and `AddFieldProblems()` in `src/Web/ExceptionHandling/`. They register the texts a package declares
as `ErrorText`, translate the standard validator codes without a field name, say a kept sentence in the reader's language, and answer validators and model binding in one shape:
[error texts](../Abstractions/Foundation/Errors/errors.md).

## Reader's language

`AddReaderLanguage()`, `UseReaderLanguage()` and `HttpContext.ReaderCulture()` belong in Core's `src/Web/Localization/`. Controllers then
write each `LocalizedText` in the language error translation picks for the request, and a JSON answer names that language and varies by
`Accept-Language`: [localized texts](../Abstractions/Foundation/Localization/localized-texts.md).

## Precompressed files

`UsePrecompressedStaticFiles()` belongs in Core's `src/Web/Compression/`, beside `AddBrotliGzipCompression`. It answers a
web root file from the `.br` or `.gz` copy a build left beside it, under the file's own content type and cache headers:
[precompressed files](Web/Compression/precompressed-files.md).

## UTC clock

`UtcClock` belongs in Core's `src/Foundation/Time/`. It implements the kernel's `IUtcClock` over a `TimeProvider`.
`UtcNow` is at offset zero and cut down, never rounded, to whole microseconds, so a time stored in a `timestamptz`
reads back equal. `AddUtcClock()` registers it once, over the registered `TimeProvider` or the system one, and keeps
an earlier `IUtcClock`. A test drives it through a fake `TimeProvider`.

## Failure streak

`FailureStreak` belongs in Core's `src/Foundation/Logging/`. One background loop owns one and asks it before each failure
line: the first failure of a streak and each new failure name are due, then each name once a minute. `End()` after a good
pass gives the counts and the duration for one recovery line, or null. It writes no log itself and is not thread-safe.

## Service-client credentials

`ServiceClientExtensions` belongs in Core's `src/Http/Auth/OAuth2/`, for a service's own client package whose options hold
a `BaseAddress`, an `Identity` client derived from `OAuth2TokenClientOptions` and, where it takes one, an `ApiKey`.

```csharp
services.AddOptions<OrdersClientOptions>()
    .Configure(configure)
    .ValidateServiceRoot(options => options.BaseAddress)
    .ValidateOneCredential(options => options.ApiKey, options => options.Identity)
    .ValidateOAuth2Client(options => options.Identity);
services.AddOptions<OAuth2ClientCredentialsOptions>(clientName)
    .Configure<IOptions<OrdersClientOptions>>((target, orders) => orders.Value.Identity?.CopyTo(target, orders.Value.BaseAddress!));
```

- `CopyTo` fills either grant's options; a blank `Resource` becomes the service root with its trailing slash.
- The rules' messages name the options type and those three properties, so an options type keeps the names.
- `WithoutRedirects` belongs on a client that sends an API key: a followed redirect takes the key header to whatever host
  it names. It adjusts the primary handler, one set after the call too, so a consumer's own handler, proxy and certificates
  stay.
- Which clients take the token, and when the credential is chosen, stays with each client package.

## Exception messages in outputs

`ExceptionOutput` belongs in Core's `src/Observability/Logging/`. An exception's message can quote a row, a token or a
connection string, so logs, spans and the crash report hold its type, SQLSTATE and frames, inner exceptions included.

- `ReportCrashesWithoutMessages()` is the first line of `Main`; the process then exits 1 on an unhandled exception.
- `builder.KeepExceptionMessagesOut("Orders refuses to start")` comes after the logger factory is registered (after
  `AddApiDefaults`). It wraps that factory, so every category and sink is covered, and an exception in a value, a list or a
  scope of an event too.
- The arguments are how the host's own refusals begin: an `InvalidOperationException` that starts so keeps its message
  everywhere, because an operator cannot act without it. Name only texts that hold settings and type names. The set, the
  span listener and the crash report are process-wide.
- Kept without naming: core's refusal of a store at another level and the service container's own errors. The crash report
  also keeps an `OptionsValidationException` and an `AppException` other than `Unexpected`.
- Not covered: a message a call site passes on as text, without the exception.

## Host verbs

`ServiceVerbGuard` and `ServiceVerbList` belong in Core's `src/Meta/`, beside `ServiceHost`, which refuses an unknown verb.

- `ServiceVerbGuard.GuardAsync`, or `verbs.AddGuardedHostVerb(name, run)`: a `DbException`, `DbUpdateException` or
  `TimeoutException` exits 1 and a cancellation 130, each with one stderr line that never quotes the message. Any other
  exception escapes.
- `ServiceVerbList` holds a host's verbs, guards each host verb and answers `help`, `--help` and `-h` with their names. It
  takes the command line and what the host does with no verb. It stands in for `ServiceHost`: at the move `help` goes
  there, over `ServiceVerbs`' own names, and the list goes away.

## Schedule slots

`ScheduleSlots` and `DailyWindow` belong in Core's `src/Jobs/Core/`. `Next` finds the next slot of a cron expression or of an
interval, in a time zone and an optional daily window; `inclusive` says whether the instant given may be the slot itself.

- A cron expression is wall time in the zone, an interval is elapsed time. A window holds its start and not its end, and may
  wrap midnight; one that opens and closes at the same time holds the whole day.
- A slot outside the window moves to the window's next start: an interval falls due there, a cron expression at its first
  time from there on. A cron expression with no time in the window has no slot (null).
- A clock change that skips a time of the expression or the window's start moves it to the end of the gap. One that repeats
  it takes the first of the two; a slot already past the window's first start waits for its second. A repeating expression
  (`*/30`) and an interval go on through the repeated hour.

`CronExpressions` belongs in Core's `src/Foundation/Time/Parsers/`. `TryParse` reads text of five fields, or six with seconds,
as `CronExpressionParser` does, and returns false where that throws.

## Drain loop

`DrainLoop` belongs in Core's `src/Jobs/Core/`, beside `AddPeriodicJob`. It is the loop of a worker that drains a queue: a tick
that finds work is followed by the next one at once, any other by a wait. A `BackgroundService` checks its switches, then runs it.

```csharp
var loop = new DrainLoop(clock, (delay, token) => Task.Delay(delay, timeProvider, token))
{
    IdleDelay = () => options.CurrentValue.PollInterval,
    FailureDelay = () => TimeSpan.FromSeconds(15),
    OnFailed = (exceptionType, failureCount, delay) => LogTickFailed(exceptionType, failureCount, (long)delay.TotalMilliseconds),
    OnRecovered = recovery => LogTickRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds),
};
await loop.RunAsync(async token => await queue.ProcessDueAsync(token) > 0, stoppingToken);
```

- Failures go through a `FailureStreak`: `OnFailed` gets the due ones by name and SQLSTATE, never by message, and `OnRecovered` the end.
- Both delays are read before each wait. A signal's `WaitAsync(delay, token)` as the wait ends it sooner when work arrives.
- Work on a fixed interval stays with `AddPeriodicJob`. That job waits its interval after every pass, logs each failed pass, by type
  name or in full, logs no recovery, and counts a pass that logs its own failure as `succeeded`. At the move the job can take the
  streak and a "run again" answer, and this loop goes.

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

## Range upserts by key

`PostgresReadRepository<TEntity>` and `PostgresUpsertRangeRepository<TEntity, TKey>` belong in Core's
`src/Data/Postgres/Repositories/`, and `ChangeTrackerExtensions` in `src/Data/EntityFrameworkCore/ChangeTracking/`. They take
EF's `DbContext`. A table's repository supplies the conflict check and its error, the upsert and the readback command, a row
error only it knows, and `mapFailure`.

- One `UpsertRangeAsync` call validates the range, checks the stored rows, then writes in one `NpgsqlBatch`: the upsert,
  then a readback of every key. It joins the context's open transaction, else opens its own.
- The upsert returns each written row's stored `id` and `is_inserted`. The readback returns one row per input in order: its
  position from zero, the stored id and whether the stored row matches.
- `UpsertRangeResultReader` pairs both results by the stored id, which an update keeps whatever id was proposed. It
  refuses a written row of no input, an input without its readback row, a position out of order and a row past the last input.
- `mapFailure` maps an expected `PostgresException`. Check SQLSTATE and the constraint, and return null to propagate it.
- `RequireNoPendingChanges` and `RequireUntracked` refuse a context whose tracked work the direct write would miss.
- A completed range logs event 2101 at `Debug`; its id comes from SCFD's table until the move.

## PostgreSQL commands

`NpgsqlConnectionExtensions` belongs in Core's `src/Data/Postgres/Commands/`. On a plain `NpgsqlConnection`, inside an
optional transaction: `Command` builds a command from `(name, value)` pairs, a null value sent as `DBNull`;
`ExecuteAsync` returns the rows changed, `ScalarAsync` the first column of the first row and `ReadAllAsync` every row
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
