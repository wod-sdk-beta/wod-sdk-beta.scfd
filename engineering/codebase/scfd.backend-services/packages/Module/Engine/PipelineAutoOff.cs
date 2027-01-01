using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds a pipeline's failure threshold and turns its collecting schedules off when it is met.</summary>
/// <remarks>Call after a run's completion commits; the count is read from <c>scfd.runs</c>, never stored.</remarks>
public sealed partial class PipelineAutoOff(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IOptions<ScfdEngineOptions> options,
    IUtcClock clock,
    ILogger<PipelineAutoOff> logger)
{
    /// <summary>Holds the maximum allowed threshold for consecutive failed runs.</summary>
    public const int MaxAfter = 1000;

    /// <summary>Tells whether a schedule kind counts toward the auto-off; Post Content Processing never does.</summary>
    /// <param name="kind">The schedule's work kind.</param>
    /// <returns>True for capture, check, refresh, Post Preview Capture and Post FollowUp Capture.</returns>
    internal static bool IsCollecting(WorkType kind)
    {
        return kind is WorkType.Capture or WorkType.Check or WorkType.Refresh or WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture;
    }

    /// <summary>Turns the pipeline's collecting schedules off once its failed runs reach the count.</summary>
    /// <param name="connection">The caller's open connection.</param>
    /// <param name="transaction">The caller's transaction, which holds the scheduler lock.</param>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="now">The current time.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>Whether this call turned schedules off and wrote the record.</returns>
    internal async Task<bool> TurnOffIfDueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (await PostgresPipelineRepository.LockAutoOffAsync(connection, transaction, pipelineId, ct) is not { } stored)
            return false;

        int after = stored.After ?? options.Value.AutoOffAfter;

        if (after <= 0)
            return false;

        if (await PostgresRunRepository.ReadFailedStreakAsync(connection, transaction, pipelineId, stored.Since, after, ct) is not { } streak
            || streak.Failed != after)
            return false;

        List<string> kinds = await PostgresPipelineRepository.TurnOffCollectingAsync(connection, transaction, pipelineId, ct);

        if (kinds.Count == 0)
            return false;

        await PostgresPipelineRepository.RecordAutoOffAsync(connection, transaction, pipelineId, streak.NewestId, after, streak.NewestOutcome,
            now, ct);
        string workTypes = string.Join(",", kinds.Order(StringComparer.Ordinal));
        LogSchedulesTurnedOff(pipelineId, workTypes, after, streak.NewestId, streak.NewestOutcome);
        return true;
    }

    /// <summary>Checks a pipeline after one of its runs ended failed, in its own transaction.</summary>
    /// <param name="pipelineId">The pipeline the run belongs to.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>A task that completes when the check is committed.</returns>
    internal async Task AfterFailedRunAsync(Guid pipelineId, CancellationToken ct)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        // The scheduler's gate comes first, as in the stage save and the pipeline update.
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, ct);
        await TurnOffIfDueAsync(connection, transaction, pipelineId, clock.UtcNow, ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>Reads the pipeline's threshold, its failed runs in a row so far and the turn-off record.</summary>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>The state, or NotFound for an unknown pipeline.</returns>
    public async Task<Result<PipelineAutoOffState>> ReadAsync(Guid pipelineId, CancellationToken ct = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);

        if (await PostgresPipelineRepository.ReadAutoOffAsync(connection, pipelineId, ct) is not { } stored)
            return Result<PipelineAutoOffState>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

        int failures = await PostgresRunRepository.CountFailedInARowAsync(connection, pipelineId, stored.Since, ct);

        return Result<PipelineAutoOffState>.Ok(new(stored.After ?? options.Value.AutoOffAfter, stored.After is null, failures, stored.Off));
    }

    /// <summary>Sets the pipeline's own threshold; it never turns a schedule on or off.</summary>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="after">Failed runs that turn it off, 0–1000 (0 never); null takes the host's value.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>The state after the write, Validation outside 0–1000, or NotFound for an unknown pipeline.</returns>
    public async Task<Result<PipelineAutoOffState>> SetAfterAsync(
        Guid pipelineId,
        int? after,
        CancellationToken ct = default)
    {
        if (after is < 0 or > MaxAfter)
            return Result<PipelineAutoOffState>.Fail(EngineErrorTexts.AutoOffCountOutOfRange.ToError(AppErrorType.Validation, [("From", 0), ("To", MaxAfter)]));

        await using (NpgsqlConnection connection = await database.OpenConnectionAsync(ct))
        {
            if (await PostgresPipelineRepository.SetAutoOffAfterAsync(connection, pipelineId, after, ct) == 0)
                return Result<PipelineAutoOffState>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        }

        return await ReadAsync(pipelineId, ct);
    }

    [LoggerMessage(EventId = 1018, Level = LogLevel.Warning, Message = "Pipeline {PipelineId} turned its {WorkTypes} schedules off "
        + "after {FailureCount} failed runs in a row; run {FailedRunId} ended {FetchOutcomeType}")]
    private partial void LogSchedulesTurnedOff(
        Guid pipelineId,
        string workTypes,
        int failureCount,
        Guid failedRunId,
        string? fetchOutcomeType);
}

/// <summary>Represents a pipeline's automatic schedule turn-off state.</summary>
/// <param name="After">The failed runs in a row that turn its collecting schedules off; <c>0</c> never does.</param>
/// <param name="IsFromDefault">Whether <paramref name="After"/> is the host's value, the pipeline having none.</param>
/// <param name="Failures">The failed runs in a row so far.</param>
/// <param name="Off">The turn-off in force, or null when there is none.</param>
public sealed record PipelineAutoOffState(
    int After,
    bool IsFromDefault,
    int Failures,
    PipelineAutoOffModel? Off);
