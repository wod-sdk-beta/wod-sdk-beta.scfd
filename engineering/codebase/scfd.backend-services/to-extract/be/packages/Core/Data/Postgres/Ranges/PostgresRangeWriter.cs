using System.Transactions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Ranges;

/// <summary>Writes a range in bounded groups, with one parameterized statement per input.</summary>
/// <remarks>Both paths own the connection. Independent writes can survive a later failure or cancellation.</remarks>
public sealed class PostgresRangeWriter
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly int _groupSize;

    /// <summary>Creates a range writer over a caller-owned data source.</summary>
    /// <param name="dataSource">The PostgreSQL data source.</param>
    /// <param name="groupSize">The maximum number of commands in one round trip.</param>
    public PostgresRangeWriter(NpgsqlDataSource dataSource, int groupSize = 256)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(groupSize);
        _dataSource = dataSource;
        _groupSize = groupSize;
    }

    /// <summary>Writes all groups in one transaction and returns the ordered affected row counts.</summary>
    /// <typeparam name="T">The input type.</typeparam>
    /// <param name="items">The inputs in execution order.</param>
    /// <param name="sql">One parameterized DML statement.</param>
    /// <param name="bind">Binds the parameters for one item.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>One result per input after a successful commit.</returns>
    public Task<IReadOnlyList<Result<int>>> WriteRangeAsync<T>(
        IEnumerable<T> items,
        string sql,
        Action<NpgsqlParameterCollection, T> bind,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(items, sql, bind, null, cancellationToken);
    }

    /// <summary>Commits independent items and returns recognized constraint failures at their input positions.</summary>
    /// <typeparam name="T">The input type.</typeparam>
    /// <param name="items">The independent inputs in execution order.</param>
    /// <param name="sql">One parameterized DML statement.</param>
    /// <param name="bind">Binds the parameters for one item.</param>
    /// <param name="mapFailure">Maps an expected immediate constraint violation. Return null to propagate it.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>One affected row count or error per input.</returns>
    public Task<IReadOnlyList<Result<int>>> WritePerItemRangeAsync<T>(
        IEnumerable<T> items,
        string sql,
        Action<NpgsqlParameterCollection, T> bind,
        Func<PostgresException, AppError?> mapFailure,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mapFailure);
        return ExecuteAsync(items, sql, bind, mapFailure, cancellationToken);
    }

    private async Task<IReadOnlyList<Result<int>>> ExecuteAsync<T>(
        IEnumerable<T> items,
        string sql,
        Action<NpgsqlParameterCollection, T> bind,
        Func<PostgresException, AppError?>? mapFailure,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentNullException.ThrowIfNull(bind);
        cancellationToken.ThrowIfCancellationRequested();

        if (Transaction.Current is not null)
            throw new NotSupportedException("The range writer owns its transaction. An ambient transaction is active.");

        var independent = mapFailure is not null;
        if (independent && !new NpgsqlConnectionStringBuilder(_dataSource.ConnectionString).IncludeFailedBatchedCommand)
            throw new InvalidOperationException("Per-item writes require Include Failed Batched Command=true.");

        using var groups = items.Chunk(_groupSize).GetEnumerator();
        if (!groups.MoveNext())
            return [];

        var results = new List<Result<int>>();
        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = independent ? null : await connection.BeginTransactionAsync(cancellationToken);
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var batch = new NpgsqlBatch(connection, transaction) { EnableErrorBarriers = independent };
            foreach (var item in groups.Current)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var command = new NpgsqlBatchCommand(sql);
                bind(command.Parameters, item);
                batch.BatchCommands.Add(command);
            }

            cancellationToken.ThrowIfCancellationRequested();
            await ExecuteGroupAsync(batch, results, mapFailure, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        } while (groups.MoveNext());

        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);

        return results;
    }

    private static async Task ExecuteGroupAsync(
        NpgsqlBatch batch,
        List<Result<int>> results,
        Func<PostgresException, AppError?>? mapFailure,
        CancellationToken cancellationToken)
    {
        Dictionary<NpgsqlBatchCommand, AppError>? failures = null;

        try
        {
            await batch.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (NpgsqlException exception) when (mapFailure is not null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            failures = MapFailures(batch, exception, mapFailure);
            if (failures is null)
                throw;
        }

        for (var position = 0; position < batch.BatchCommands.Count; position++)
        {
            var command = batch.BatchCommands[position];
            if (failures is not null && failures.TryGetValue(command, out var error))
                results.Add(Result<int>.Fail(error));
            else if (command.RecordsAffected >= 0)
                results.Add(Result<int>.Ok(command.RecordsAffected));
            else
                throw new InvalidOperationException("A range command returned no DML count or attributable failure.");
        }
    }

    private static Dictionary<NpgsqlBatchCommand, AppError>? MapFailures(
        NpgsqlBatch batch,
        NpgsqlException exception,
        Func<PostgresException, AppError?> mapFailure)
    {
        IReadOnlyList<Exception> errors = exception.InnerException is AggregateException aggregate
            ? aggregate.Flatten().InnerExceptions
            : [exception];
        var failedCommands = new HashSet<NpgsqlBatchCommand>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < batch.BatchCommands.Count; i++)
        {
            if (batch.BatchCommands[i].RecordsAffected < 0)
                failedCommands.Add(batch.BatchCommands[i]);
        }

        if (failedCommands.Count != errors.Count)
            return null;

        var failures = new Dictionary<NpgsqlBatchCommand, AppError>(ReferenceEqualityComparer.Instance);
        foreach (var error in errors)
        {
            if (error is not PostgresException
                {
                    SqlState: PostgresErrorCodes.CheckViolation or PostgresErrorCodes.UniqueViolation
                        or PostgresErrorCodes.NotNullViolation or PostgresErrorCodes.ForeignKeyViolation
                        or PostgresErrorCodes.ExclusionViolation,
                    BatchCommand: { } command
                } postgres || !failedCommands.Remove(command) || mapFailure(postgres) is not { } mapped)
                return null;
            failures.Add(command, mapped);
        }

        return failures.Count == 0 ? null : failures;
    }
}
