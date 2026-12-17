using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;

using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);
using WrittenRange = (
    IReadOnlyList<(int InputIndex, UpsertOutcomeModel<Guid> Outcome)> Outcomes,
    IReadOnlyList<RangeWriteFailureModel> Failures);

/// <summary>Accesses retained content rows and upserts ranges of them by their unique key.</summary>
/// <typeparam name="TEntity">A retained content row.</typeparam>
/// <typeparam name="TKey">The unique key an upsert matches a stored row by.</typeparam>
/// <param name="context">The SCFD context.</param>
/// <param name="validator">The row validator.</param>
/// <param name="clock">The clock that stamps the written rows.</param>
/// <param name="logger">The repository's logger.</param>
/// <remarks>Join a range to a wider unit by opening the context's transaction first; the caller then commits.</remarks>
internal abstract class PostgresContentUpsertRepository<TEntity, TKey>(
    ScfdDbContext context,
    IValidator<TEntity> validator,
    TimeProvider clock,
    ILogger logger)
    : PostgresContentRepository<TEntity>(context, validator), IUpsertRangeRepository<TEntity, Guid>
    where TEntity : class, IEntityWithId<Guid>
    where TKey : notnull
{
    private readonly ScfdDbContext store = context;

    private readonly IValidator<TEntity> rowValidator = validator;

    /// <summary>Gets the name of the repository's table.</summary>
    protected abstract string TableName { get; }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
        IReadOnlyList<RangeWriteFailureModel>>> UpsertRangeAsync(
        IReadOnlyList<TEntity> entities,
        UpsertRangeOptions options = default,
        CancellationToken cancellationToken = default)
    {
        RequireAtomicWrite(options);
        ArgumentNullException.ThrowIfNull(entities);
        RequireNoPendingChanges();

        var started = clock.GetTimestamp();
        var (validIndices, rejections) = ValidateRange(entities, rowValidator, options, cancellationToken);
        if (rejections.Count > 0 && options.ValidationProcessingMethod == RangeProcessingMethod.Atomic)
            return UpsertRangeResultFactory.Fail<Guid>(entities.Count, rejections);

        IReadOnlyList<(int InputIndex, UpsertOutcomeModel<Guid> Outcome)> outcomes = [];
        var isProvisional = false;
        if (validIndices.Count > 0)
        {
            TEntity[] rows = [.. validIndices.Select(index => entities[index])];
            isProvisional = store.Database.CurrentTransaction is not null;
            (outcomes, var failures) = await WriteAsync(rows, validIndices, cancellationToken);
            if (failures.Count > 0)
                return UpsertRangeResultFactory.Fail<Guid>(entities.Count, InInputOrder(rejections, failures));
        }

        if (logger.IsEnabled(LogLevel.Debug))
        {
            var counts = outcomes.CountBy(item => item.Outcome.ActionType).ToDictionary();
            // This repository writes atomically, so no item fails on its own.
            logger.RangeUpserted(
                typeof(TEntity).Name,
                counts.GetValueOrDefault(UpsertActionType.Inserted),
                counts.GetValueOrDefault(UpsertActionType.Updated),
                counts.GetValueOrDefault(UpsertActionType.Unchanged),
                rejections.Count,
                failedCount: 0,
                isProvisional,
                (long)clock.GetElapsedTime(started).TotalMilliseconds);
        }

        return UpsertRangeResultFactory.Complete(entities.Count, outcomes, rejections);
    }

    /// <summary>Validates the complete range before any of it reaches SQL.</summary>
    /// <param name="entities">The proposed rows in input order.</param>
    /// <param name="validator">The row validator.</param>
    /// <param name="options">The range's policies.</param>
    /// <param name="cancellationToken">Cancels validation.</param>
    /// <returns>The eligible input indices and the rejections, both in input order.</returns>
    protected abstract RangeValidation ValidateRange(
        IReadOnlyList<TEntity> entities,
        IValidator<TEntity> validator,
        UpsertRangeOptions options,
        CancellationToken cancellationToken);

    /// <summary>Gets the unique key of a proposed row.</summary>
    /// <param name="row">The proposed row.</param>
    /// <returns>The row's key.</returns>
    protected abstract TKey KeyOf(TEntity row);

    /// <summary>Reads the unique key of a row the upsert command wrote.</summary>
    /// <param name="reader">The command's reader, on that row.</param>
    /// <returns>The written row's key.</returns>
    protected abstract TKey ReadKey(NpgsqlDataReader reader);

    /// <summary>Creates the query that compares the range with the stored rows before the write.</summary>
    /// <param name="rows">The eligible rows in order.</param>
    /// <returns>A command returning one row per eligible row, in order.</returns>
    protected abstract NpgsqlBatchCommand PreflightCommand(IReadOnlyList<TEntity> rows);

    /// <summary>Reads the stored conflict of one eligible row.</summary>
    /// <param name="row">The eligible row.</param>
    /// <param name="reader">The preflight reader, on the answer for that row.</param>
    /// <returns>The conflict, or null when the row can be written.</returns>
    protected abstract AppError? PreflightError(TEntity row, NpgsqlDataReader reader);

    /// <summary>Creates the command that inserts new rows and updates the mutable columns of changed ones.</summary>
    /// <param name="rows">The eligible rows in order.</param>
    /// <param name="now">The range's audit time.</param>
    /// <returns>A command returning each written row's key, then <c>is_inserted</c> as its last column.</returns>
    protected abstract NpgsqlBatchCommand UpsertCommand(IReadOnlyList<TEntity> rows, DateTimeOffset now);

    /// <summary>Creates the command that reads every eligible row back by key.</summary>
    /// <param name="rows">The eligible rows in order.</param>
    /// <returns>A command returning each position, its stored id and whether the stored row matches.</returns>
    protected abstract NpgsqlBatchCommand ReadbackCommand(IReadOnlyList<TEntity> rows);

    /// <summary>Maps a violated constraint of the repository's table to its domain error.</summary>
    /// <param name="exception">The violation.</param>
    /// <returns>The error, or null when the exception must propagate.</returns>
    protected abstract AppError? ConstraintError(PostgresException exception);

    /// <summary>Creates a command from positional parameters.</summary>
    /// <param name="sql">The command's text.</param>
    /// <param name="parameters">The values, the first one bound to <c>$1</c>.</param>
    /// <returns>The command.</returns>
    protected static NpgsqlBatchCommand Command(string sql, params ReadOnlySpan<NpgsqlParameter> parameters)
    {
        var command = new NpgsqlBatchCommand(sql);
        foreach (var parameter in parameters)
            command.Parameters.Add(parameter);

        return command;
    }

    /// <summary>Binds one column of the range as an array, in row order.</summary>
    /// <typeparam name="TValue">The column's mapped type.</typeparam>
    /// <param name="rows">The eligible rows in order.</param>
    /// <param name="valueOf">Selects a row's value.</param>
    /// <returns>The array parameter.</returns>
    protected static NpgsqlParameter Column<TValue>(IReadOnlyList<TEntity> rows, Func<TEntity, TValue> valueOf)
    {
        return new NpgsqlParameter<TValue[]> { TypedValue = [.. rows.Select(valueOf)] };
    }

    private static void RequireAtomicWrite(UpsertRangeOptions options)
    {
        if (!Enum.IsDefined(options.ValidationProcessingMethod) || !Enum.IsDefined(options.WriteProcessingMethod))
            throw new ArgumentOutOfRangeException(nameof(options));

        if (options.WriteProcessingMethod == RangeProcessingMethod.PerItem)
            throw new NotSupportedException("This repository requires an atomic database write.");
    }

    private void RequireNoPendingChanges()
    {
        if (!store.ChangeTracker.AutoDetectChangesEnabled)
            store.ChangeTracker.DetectChanges();

        if (store.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Save pending changes before upserting content rows.");
    }

    /// <summary>Refuses a range with a tracked copy, which the direct write would leave stale.</summary>
    private void RequireUntracked(TEntity[] rows)
    {
        var keys = rows.Select(KeyOf).ToHashSet();
        if (store.ChangeTracker.Entries<TEntity>().Any(entry => keys.Contains(KeyOf(entry.Entity))))
            throw new InvalidOperationException("Upsert content rows from a scope that tracks none of them.");
    }

    private async Task<WrittenRange> WriteAsync(
        TEntity[] rows,
        IReadOnlyList<int> inputIndices,
        CancellationToken cancellationToken)
    {
        RequireUntracked(rows);

        // READ COMMITTED gives the readback a snapshot of its own, after any concurrent writer committed.
        var joined = store.Database.CurrentTransaction;
        await using var owned = joined is null
            ? await store.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            : null;
        try
        {
            var transaction = (NpgsqlTransaction)(joined ?? owned!).GetDbTransaction();
            var conflicts = await CheckStoredAsync(rows, inputIndices, transaction, cancellationToken);
            if (conflicts.Count > 0)
                return ([], conflicts);

            var written = await ExecuteAsync(rows, inputIndices, transaction, cancellationToken);
            if (owned is not null && written.Failures.Count == 0)
                await owned.CommitAsync(cancellationToken);

            return written;
        }
        catch (PostgresException exception) when (RecognizedError(exception) is { } error)
        {
            return ([], [RangeWriteFailureModel.Write(error)]);
        }
    }

    private async Task<IReadOnlyList<RangeWriteFailureModel>> CheckStoredAsync(
        TEntity[] rows,
        IReadOnlyList<int> inputIndices,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var batch = new NpgsqlBatch(transaction.Connection, transaction);
        batch.BatchCommands.Add(PreflightCommand(rows));

        List<RangeWriteFailureModel> conflicts = [];
        await using var reader = await batch.ExecuteReaderAsync(cancellationToken);
        for (var position = 0; await reader.ReadAsync(cancellationToken); position++)
        {
            if (PreflightError(rows[position], reader) is { } error)
                conflicts.Add(RangeWriteFailureModel.Write(error, inputIndices[position]));
        }

        return conflicts;
    }

    private async Task<WrittenRange> ExecuteAsync(
        TEntity[] rows,
        IReadOnlyList<int> inputIndices,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));

        // Error barriers stay off: a failed write skips the readback and fails the transaction.
        await using var batch = new NpgsqlBatch(transaction.Connection, transaction);
        batch.BatchCommands.Add(UpsertCommand(rows, now));
        batch.BatchCommands.Add(ReadbackCommand(rows));
        await using var reader = await batch.ExecuteReaderAsync(cancellationToken);

        Dictionary<TKey, UpsertActionType> actions = [];
        var isConfirmed = true;
        while (await reader.ReadAsync(cancellationToken))
        {
            var isInserted = reader.GetBoolean(reader.FieldCount - 1);
            isConfirmed &= actions.TryAdd(
                ReadKey(reader), isInserted ? UpsertActionType.Inserted : UpsertActionType.Updated);
        }

        await reader.NextResultAsync(cancellationToken);
        List<(int InputIndex, UpsertOutcomeModel<Guid> Outcome)> outcomes = new(rows.Length);
        List<RangeWriteFailureModel> failures = [];
        var position = 0;
        for (; await reader.ReadAsync(cancellationToken); position++)
        {
            if (position == rows.Length || reader.GetInt64(0) != position)
            {
                isConfirmed = false;
                break;
            }

            var key = KeyOf(rows[position]);
            var isWritten = actions.Remove(key, out var action);
            if (await reader.IsDBNullAsync(1, cancellationToken) || !reader.GetBoolean(2))
            {
                var error = ContentUpsertErrors.StoredRowDiffers(typeof(TEntity).Name, key);
                failures.Add(RangeWriteFailureModel.Write(error, inputIndices[position]));
                continue;
            }

            outcomes.Add((inputIndices[position], new UpsertOutcomeModel<Guid>
            {
                ActionType = isWritten ? action : UpsertActionType.Unchanged,
                StoredValue = reader.GetGuid(1),
            }));
        }

        // Every written key belongs to one input, and every input has one row in the readback.
        if (!isConfirmed || position != rows.Length || actions.Count > 0)
            failures.Add(RangeWriteFailureModel.Write(ContentUpsertErrors.UnexpectedRows(typeof(TEntity).Name)));

        return (outcomes, failures);
    }

    private AppError? RecognizedError(PostgresException exception)
    {
        return exception.SchemaName == ScfdDbContext.Schema && exception.TableName == TableName
            ? ConstraintError(exception)
            : null;
    }

    private static IReadOnlyList<RangeWriteFailureModel> InInputOrder(
        IReadOnlyList<IndexedRangeWriteFailureModel> rejections,
        IReadOnlyList<RangeWriteFailureModel> failures)
    {
        var indexed = rejections
            .Concat(failures.OfType<IndexedRangeWriteFailureModel>())
            .OrderBy(failure => failure.InputIndex);

        return [.. indexed, .. failures.Where(failure => failure is not IndexedRangeWriteFailureModel)];
    }
}
