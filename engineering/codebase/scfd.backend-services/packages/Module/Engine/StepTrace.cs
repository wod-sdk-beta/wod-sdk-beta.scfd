using System.Text.Json;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Records the operations of a single claim as it works.</summary>
internal sealed partial class StepTrace(
    NpgsqlDataSource database, StepItem item, string leaseOwner, TimeProvider clock, ILogger logger, CancellationToken workerToken)
    : ICaptureProcessTrace
{
    private readonly List<RunOperationModel> operations = [];

    internal string Snapshot() => StoredText.CleanJson(StoreJson.Write(operations));

    internal async Task<int> BeginAsync(string key)
    {
        int index = operations.Count;
        operations.Add(new(key, clock.GetUtcNow()));
        await PublishAsync();

        return index;
    }

    internal void End(int index, StepOperationResult result)
        => operations[index] = operations[index] with { FinishedAtUtc = clock.GetUtcNow(), Result = result };

    /// <inheritdoc />
    Task<T> ICaptureProcessTrace.RunOperationAsync<T>(string key, Func<Task<T>> execute,
        Func<T, StepOperationResult>? describe) => RunAsync(key, execute, describe);

    internal async Task<T> RunAsync<T>(string key, Func<Task<T>> execute, Func<T, StepOperationResult>? describe = null)
    {
        int index = await BeginAsync(key);
        T value;

        try
        {
            value = await execute();
            End(index, describe?.Invoke(value) ?? new());
        }
        catch (Exception error)
        {
            End(index, Failure(error));
            await PublishAsync();
            throw;
        }

        await PublishAsync();

        return value;
    }

    internal async Task PublishAsync()
    {
        try
        {
            await using var connection = await database.OpenConnectionAsync(workerToken);
            await connection.ExecuteAsync(null, """
                UPDATE scfd.step_attempts a SET operations=@operations::jsonb
                FROM scfd.work_item w
                WHERE a.work_item_id=@item AND a.attempt=@attempt AND a.finished_at IS NULL
                  AND w.id=a.work_item_id AND w.lease_owner=@owner AND w.lease_until>@now
                """, workerToken, ("operations", Snapshot()), ("item", item.WorkItemId), ("attempt", item.Attempt + 1),
                ("owner", leaseOwner), ("now", clock.GetUtcNow()));
        }
        catch (NpgsqlException error)
        {
            LogProgressPublishFailed(item.WorkItemId, ExceptionNames.NameOf(error));
        }
    }

    internal static StepOperationResult Failure(Exception error) => error switch
    {
        OperationCanceledException => new(StepOperationStatus.Interrupted, Message: "The operation was interrupted."),
        JsonException { LineNumber: long line, BytePositionInLine: long offset } => new(StepOperationStatus.Failed,
            Message: $"Invalid JSON at line {line + 1}, byte {offset}."),
        JsonException => new(StepOperationStatus.Failed, Message: "The JSON did not match the expected shape."),
        _ => new(StepOperationStatus.Failed, Message: ExceptionNames.NameOf(error)),
    };

    [LoggerMessage(EventId = 1017, Level = LogLevel.Warning,
        Message = "Operation progress of work item {WorkItemId} not published ({ExceptionType})")]
    private partial void LogProgressPublishFailed(Guid workItemId, string exceptionType);
}
