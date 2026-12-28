using System.Data;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Records the operations of a single claim as it works.</summary>
internal sealed partial class StepTrace(
    NpgsqlDataSource database, StepItem item, string leaseOwner, IUtcClock clock, ILogger logger, CancellationToken workerToken)
    : ICaptureProcessTrace
{
    /// <summary>Holds how many refused captures a trace names, and how much of each address it keeps.</summary>
    private const int MaxRefusedShown = 10, MaxRefusedAddress = 300;

    private readonly List<RunOperationModel> operations = [];
    private readonly List<string> refused = [];

    /// <summary>Gets or sets the connection of the step's last request lease, which holds a host's lock while open.</summary>
    internal NpgsqlConnection? LeaseConnection { get; set; }

    /// <summary>Gets which captures the store refused and the kind of each refusal, or null when it took all.</summary>
    internal string? Refused => refused.Count == 0 ? null
        : $"Refused {refused.Count}: {string.Join(", ", refused.Take(MaxRefusedShown))}{(refused.Count > MaxRefusedShown ? ", …" : "")}.";

    /// <summary>Notes a capture the store refused, by its address or key and the refusal's kind alone.</summary>
    internal void Refuse(Capture capture, Exception refusal)
    {
        // A stored trace holds no credentials, so an address goes without the user a URL may name.
        string name = Uri.TryCreate(capture.Url, UriKind.Absolute, out Uri? url) && url.Scheme is "http" or "https"
            ? url.GetComponents(UriComponents.AbsoluteUri & ~UriComponents.UserInfo, UriFormat.UriEscaped) : capture.ExternalKey;
        string kind = refusal is WorkCompletion.StoreRefusalException { ErrorType: var type } ? type.ToString() : ExceptionNames.NameOf(refusal);
        refused.Add($"{(name.Length > MaxRefusedAddress ? TextExtensions.Cut(name, MaxRefusedAddress) + "…" : name)} ({kind})");
    }

    internal string Snapshot() => StoredText.CleanJson(StoreJson.Write(operations));

    internal async Task<int> BeginAsync(string key)
    {
        int index = operations.Count;
        operations.Add(new(key, clock.UtcNow));
        await PublishAsync();

        return index;
    }

    internal void End(int index, StepOperationResult result)
        => operations[index] = operations[index] with { FinishedAtUtc = clock.UtcNow, Result = result };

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
            // A held lease's connection carries the write: a second one could wait for that host lock's own waiters.
            await using var own = LeaseConnection is { State: ConnectionState.Open } ? null : await database.OpenConnectionAsync(workerToken);
            await (own ?? LeaseConnection!).ExecuteAsync(null, """
                UPDATE scfd.step_attempts a SET operations=@operations::jsonb
                FROM scfd.work_item w
                WHERE a.work_item_id=@item AND a.attempt=@attempt AND a.finished_at IS NULL
                  AND w.id=a.work_item_id AND w.lease_owner=@owner AND w.lease_until>@now
                """, workerToken, ("operations", Snapshot()), ("item", item.WorkItemId), ("attempt", item.Attempt + 1),
                ("owner", leaseOwner), ("now", clock.UtcNow));
        }
        // The trace is a side record: only the worker's own cancellation may stop the step.
        catch (Exception error) when (error is not OperationCanceledException || !workerToken.IsCancellationRequested)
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
