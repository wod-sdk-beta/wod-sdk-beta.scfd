using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.ChangeTracking;
using WoD.Sdk.Beta.Be.Data.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Repositories;

/// <summary>Accesses rows of one table by their unique key.</summary>
/// <typeparam name="TEntity">The table's entity.</typeparam>
/// <typeparam name="TKey">The unique key an upsert matches a stored row by.</typeparam>
/// <param name="context">The context that maps the table.</param>
/// <param name="validator">The row validator.</param>
/// <param name="mapFailure">Maps an expected constraint violation. Return null to propagate it.</param>
/// <param name="clock">The clock that stamps the written rows.</param>
/// <param name="logger">The repository's logger.</param>
/// <remarks>Join a range to a wider unit by opening the context's transaction first; the caller then commits.</remarks>
public abstract class PostgresUpsertRangeRepository<TEntity, TKey>(
    DbContext context,
    IValidator<TEntity> validator,
    Func<PostgresException, AppError?> mapFailure,
    IUtcClock clock,
    ILogger logger)
    : PostgresReadRepository<TEntity>(context), IUpsertRangeRepository<TEntity, Guid>
    where TEntity : class, IEntityWithId<Guid>, IHasKey<TKey>
    where TKey : notnull
{
    private readonly DbContext _context = context;

    /// <inheritdoc />
    public async Task<Result<
        IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
        IReadOnlyList<RangeWriteFailureModel>
    >> UpsertRangeAsync(
        IReadOnlyList<TEntity> entities,
        UpsertRangeOptions options = default,
        CancellationToken cancellationToken = default)
    {
        options.RequireAtomicWrite();
        ArgumentNullException.ThrowIfNull(entities);
        _context.ChangeTracker.RequireNoPendingChanges();

        var started = clock.GetTimestamp();
        var validation = UpsertRangeValidator.Validate<TEntity, Guid, TKey>(
            entities,
            validator,
            ValidateRow,
            options,
            cancellationToken);
        var rejections = validation.Failures;
        if (rejections.Count > 0 && options.ValidationProcessingMethod == RangeProcessingMethod.Atomic)
            return UpsertRangeResultFactory.Fail<Guid>(entities.Count, rejections);

        var written = new WrittenRangeModel();
        var isProvisional = false;
        if (validation.ValidIndices.Count > 0)
        {
            TEntity[] rows = [.. validation.ValidIndices.Select(index => entities[index])];
            isProvisional = _context.Database.CurrentTransaction is not null;
            written = await WriteAsync(rows, validation.ValidIndices, cancellationToken);
            if (written.Failures.Count > 0)
                return UpsertRangeResultFactory.Fail<Guid>(entities.Count, ToInputOrder(rejections, written.Failures));
        }

        if (logger.IsEnabled(LogLevel.Debug))
        {
            var counts = written.Outcomes.CountBy(item => item.Outcome.ActionType).ToDictionary();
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

        return UpsertRangeResultFactory.Complete(entities.Count, written.Outcomes, rejections, options);
    }

    /// <summary>Gets the error only this repository knows about a proposed row.</summary>
    /// <param name="row">The proposed row.</param>
    /// <returns>The error, or null when the row has none.</returns>
    protected virtual FieldError? ValidateRow(TEntity row)
    {
        return null;
    }

    /// <summary>Creates the query that compares the range with the stored rows before the write.</summary>
    /// <param name="rows">The eligible rows in order.</param>
    /// <returns>A command returning one row per eligible row, in order.</returns>
    protected abstract NpgsqlBatchCommand BuildConflictCheckCommand(IReadOnlyList<TEntity> rows);

    /// <summary>Reads the stored conflict of one eligible row.</summary>
    /// <param name="row">The eligible row.</param>
    /// <param name="reader">The conflict check's reader, on the answer for that row.</param>
    /// <returns>The conflict, or null when the row can be written.</returns>
    protected abstract AppError? ValidateConflict(TEntity row, NpgsqlDataReader reader);

    /// <summary>Creates the command that inserts new rows and updates the mutable columns of changed ones.</summary>
    /// <param name="rows">The eligible rows in order.</param>
    /// <param name="now">The range's audit time.</param>
    /// <returns>A command returning each written row's stored <c>id</c> and <c>is_inserted</c>.</returns>
    protected abstract NpgsqlBatchCommand BuildUpsertCommand(IReadOnlyList<TEntity> rows, DateTimeOffset now);

    /// <summary>Creates the command that reads every eligible row back by key.</summary>
    /// <param name="rows">The eligible rows in order.</param>
    /// <returns>A command returning each position, its stored id and whether the stored row matches.</returns>
    protected abstract NpgsqlBatchCommand BuildReadbackCommand(IReadOnlyList<TEntity> rows);

    /// <summary>Creates a command from positional parameters.</summary>
    /// <param name="sql">The command's text.</param>
    /// <param name="parameters">The values, the first one bound to <c>$1</c>.</param>
    /// <returns>The command.</returns>
    protected static NpgsqlBatchCommand BuildCommand(string sql, params ReadOnlySpan<NpgsqlParameter> parameters)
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
    protected static NpgsqlParameter BuildColumnParameter<TValue>(
        IReadOnlyList<TEntity> rows,
        Func<TEntity, TValue> valueOf)
    {
        return new NpgsqlParameter<TValue[]> { TypedValue = [.. rows.Select(valueOf)] };
    }

    private async Task<WrittenRangeModel> WriteAsync(
        TEntity[] rows,
        IReadOnlyList<int> inputIndices,
        CancellationToken cancellationToken)
    {
        _context.ChangeTracker.RequireUntracked<TEntity, TKey>(rows);

        // READ COMMITTED gives the readback a snapshot of its own, after any concurrent writer committed.
        var joined = _context.Database.CurrentTransaction;
        await using var owned = joined is null
            ? await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
            : null;

        try
        {
            var transaction = (NpgsqlTransaction)(joined ?? owned!).GetDbTransaction();
            var conflicts = await CheckConflictsAsync(rows, inputIndices, transaction, cancellationToken);
            if (conflicts.Count > 0)
                return new WrittenRangeModel { Failures = conflicts };

            var written = await ExecuteAsync(rows, inputIndices, transaction, cancellationToken);
            if (owned is not null && written.Failures.Count == 0)
                await owned.CommitAsync(cancellationToken);

            return written;
        }
        catch (PostgresException exception) when (mapFailure(exception) is { } error)
        {
            return new WrittenRangeModel { Failures = [RangeWriteFailureModel.Write(error)] };
        }
    }

    private async Task<IReadOnlyList<RangeWriteFailureModel>> CheckConflictsAsync(
        TEntity[] rows,
        IReadOnlyList<int> inputIndices,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var batch = new NpgsqlBatch(transaction.Connection, transaction);
        batch.BatchCommands.Add(BuildConflictCheckCommand(rows));

        List<RangeWriteFailureModel> conflicts = [];
        await using var reader = await batch.ExecuteReaderAsync(cancellationToken);
        for (var position = 0; await reader.ReadAsync(cancellationToken); position++)
        {
            if (ValidateConflict(rows[position], reader) is { } error)
                conflicts.Add(RangeWriteFailureModel.Write(error, inputIndices[position]));
        }

        return conflicts;
    }

    private async Task<WrittenRangeModel> ExecuteAsync(
        TEntity[] rows,
        IReadOnlyList<int> inputIndices,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        // Error barriers stay off: a failed write skips the readback and fails the transaction.
        await using var batch = new NpgsqlBatch(transaction.Connection, transaction);
        batch.BatchCommands.Add(BuildUpsertCommand(rows, clock.UtcNow));
        batch.BatchCommands.Add(BuildReadbackCommand(rows));
        await using var reader = await batch.ExecuteReaderAsync(cancellationToken);
        var results = new UpsertRangeResultReader<TEntity, TKey>(rows, inputIndices);

        return await results.ReadAsync(reader, cancellationToken);
    }

    private static IReadOnlyList<RangeWriteFailureModel> ToInputOrder(
        IReadOnlyList<IndexedRangeWriteFailureModel> rejections,
        IReadOnlyList<RangeWriteFailureModel> failures)
    {
        var indexed = rejections
            .Concat(failures.OfType<IndexedRangeWriteFailureModel>())
            .OrderBy(failure => failure.InputIndex);

        return [.. indexed, .. failures.Where(failure => failure is not IndexedRangeWriteFailureModel)];
    }
}
