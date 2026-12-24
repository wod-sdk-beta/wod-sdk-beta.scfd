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
using WoD.Sdk.Beta.Be.Scfd.Runs;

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

    /// <summary>Holds the work kinds that count and turn off, as the SQL list the verb's five kinds spell.</summary>
    internal const string Kinds = "'capture','check','refresh','post_preview_capture','post_follow_up_capture'";

    /// <summary>Holds the outcomes that end a run because the host refused it, as an SQL list.</summary>
    private static readonly string Refusals = string.Join(',', Enum.GetValues<FetchOutcomeType>().Where(WorkCompletion.IsRefusal)
        .Select(outcome => $"'{SnakeCaseEnum<FetchOutcomeType>.ToText(outcome)}'"));

    /// <summary>Holds one run's verdict over a <c>scfd.runs</c> row aliased <c>r</c>: failed, reset or skip.</summary>
    /// <remarks>Saved listings reset a refused preview, catalog pages alone do not; a follow-up of gone items resets.</remarks>
    internal static readonly string Verdict =
        $"""
        CASE
          WHEN r.type NOT IN ('capture','check','refresh','post_preview_capture','post_follow_up_capture')
            OR r.status NOT IN ('completed','partial','failed')
            OR (r.status = 'completed' AND r.completion_reason_type = '{SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.NoItems)}') THEN 'skip'
          WHEN r.status = 'completed'
            OR r.captured + r.unchanged + CASE WHEN r.type = 'post_preview_capture' THEN r.discovered ELSE 0 END > 0 THEN 'reset'
          WHEN r.type IN ('capture','post_preview_capture') AND r.fetch_outcome_type IN ({Refusals}) THEN 'failed'
          WHEN {RunSqlConstants.HasResult}
            OR (r.type = 'post_follow_up_capture' AND r.failed = 0 AND {RunSqlConstants.HasFinishedWork}) THEN 'reset'
          WHEN r.status = 'failed' OR r.failed > 0 THEN 'failed'
          ELSE 'skip'
        END
        """;

    /// <summary>Tells whether a schedule kind counts toward the auto-off; Post Content Processing never does.</summary>
    /// <param name="kind">The schedule's work kind.</param>
    /// <returns>True for capture, check, refresh, Post Preview Capture and Post FollowUp Capture.</returns>
    internal static bool IsCollecting(WorkType kind) =>
        kind is WorkType.Capture or WorkType.Check or WorkType.Refresh or WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture;

    /// <summary>Turns the pipeline's collecting schedules off once its failed runs reach the count.</summary>
    /// <param name="connection">The caller's open connection.</param>
    /// <param name="transaction">The caller's transaction, which holds the scheduler lock.</param>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="now">The current time.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>Whether this call turned schedules off and wrote the record.</returns>
    internal async Task<bool> TurnOffIfDueAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid pipelineId,
        DateTimeOffset now, CancellationToken ct)
    {
        int? own;
        DateTimeOffset? since;
        await using (NpgsqlCommand lockRow = connection.Command(transaction,
            "SELECT auto_off_after,failures_since FROM scfd.pipelines WHERE id=@pipeline FOR NO KEY UPDATE", ("pipeline", pipelineId)))
        {
            await using NpgsqlDataReader reader = await lockRow.ExecuteReaderAsync(ct);

            if (!await reader.ReadAsync(ct))
                return false;

            own = reader.IsDBNull(0) ? null : reader.GetInt32(0);
            since = reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1);
        }

        int after = own ?? options.Value.AutoOffAfter;

        if (after <= 0)
            return false;

        Guid newest = Guid.Empty;
        string? reason = null;
        int seen = 0;
        await using (NpgsqlCommand runs = connection.Command(transaction,
            $"""
            SELECT v.id,v.verdict,v.fetch_outcome_type FROM (
                SELECT r.id,r.queued_at,r.fetch_outcome_type,r.status,{Verdict} AS verdict
                FROM scfd.runs r WHERE r.pipeline_id=@pipeline AND (@since::timestamptz IS NULL OR r.queued_at>=@since)
            ) v WHERE v.verdict<>'skip' ORDER BY v.queued_at DESC,v.id DESC LIMIT @after
            """, ("pipeline", pipelineId), ("since", since), ("after", after)))
        {
            await using NpgsqlDataReader reader = await runs.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                if (reader.GetString(1) != "failed")
                    return false;

                if (seen++ == 0)
                {
                    newest = reader.GetGuid(0);
                    reason = reader.IsDBNull(2) ? null : reader.GetString(2);
                }
            }
        }

        if (seen != after)
            return false;

        var kinds = new List<string>();
        await using (NpgsqlCommand off = connection.Command(transaction,
            $"""
            UPDATE scfd.schedules SET is_enabled=false,next_due_at=NULL
            WHERE pipeline_id=@pipeline AND type IN ({Kinds}) AND is_enabled AND mode_type<>'manual'
              AND stage_options->>'isDisabled' IS DISTINCT FROM 'true' RETURNING type
            """, ("pipeline", pipelineId)))
        {
            await using NpgsqlDataReader reader = await off.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                kinds.Add(reader.GetString(0));
        }

        if (kinds.Count == 0)
            return false;

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.pipelines SET auto_off_at=@now,auto_off_run_id=@run,auto_off_failures=@failures,auto_off_reason=@reason
            WHERE id=@pipeline
            """, ct, ("now", now), ("run", newest), ("failures", after), ("reason", reason), ("pipeline", pipelineId));
        string workTypes = string.Join(",", kinds.Order(StringComparer.Ordinal));
        LogSchedulesTurnedOff(pipelineId, workTypes, after, newest, reason);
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

    /// <summary>Starts the failure count again and clears the turn-off record, in the caller's transaction.</summary>
    /// <param name="connection">The caller's open connection.</param>
    /// <param name="transaction">The caller's transaction, which holds the scheduler lock.</param>
    /// <param name="pipelineId">The pipeline whose schedule was turned back on.</param>
    /// <param name="now">The current time: runs queued before it never count.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>A task that completes when the row is written.</returns>
    internal static Task ResumeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid pipelineId, DateTimeOffset now,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.pipelines SET failures_since=@now,auto_off_at=NULL,auto_off_run_id=NULL,auto_off_failures=NULL,auto_off_reason=NULL
            WHERE id=@pipeline
            """, ct, ("now", now), ("pipeline", pipelineId));

    /// <summary>Reads the pipeline's threshold, its failed runs in a row so far and the turn-off record.</summary>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>The state, or NotFound for an unknown pipeline.</returns>
    public async Task<Result<PipelineAutoOffState>> ReadAsync(Guid pipelineId, CancellationToken ct = default)
    {
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        int? own;
        DateTimeOffset? since;
        PipelineAutoOffModel? record = null;
        await using (NpgsqlCommand row = connection.Command(null,
            """
            SELECT auto_off_after,failures_since,auto_off_at,auto_off_run_id,auto_off_failures,auto_off_reason
            FROM scfd.pipelines WHERE id=@pipeline
            """, ("pipeline", pipelineId)))
        {
            await using NpgsqlDataReader reader = await row.ExecuteReaderAsync(ct);

            if (!await reader.ReadAsync(ct))
                return Result<PipelineAutoOffState>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));

            own = reader.IsDBNull(0) ? null : reader.GetInt32(0);
            since = reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1);
            if (!reader.IsDBNull(2) && !reader.IsDBNull(3))
                record = new PipelineAutoOffModel
                {
                    AtUtc = reader.GetFieldValue<DateTimeOffset>(2), RunId = reader.GetGuid(3),
                    Failures = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                    ReasonType = reader.IsDBNull(5) ? null : SnakeCaseEnum<FetchOutcomeType>.ReadStored(reader.GetString(5)),
                };
        }

        int failures = 0;
        await using (NpgsqlCommand runs = connection.Command(null,
            $"""
            SELECT v.verdict FROM (
                SELECT r.queued_at,r.id,{Verdict} AS verdict
                FROM scfd.runs r WHERE r.pipeline_id=@pipeline AND (@since::timestamptz IS NULL OR r.queued_at>=@since)
            ) v WHERE v.verdict<>'skip' ORDER BY v.queued_at DESC,v.id DESC LIMIT {MaxAfter}
            """, ("pipeline", pipelineId), ("since", since)))
        {
            await using NpgsqlDataReader reader = await runs.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct) && reader.GetString(0) == "failed")
                failures++;
        }

        return Result<PipelineAutoOffState>.Ok(new(own ?? options.Value.AutoOffAfter, own is null, failures, record));
    }

    /// <summary>Sets the pipeline's own threshold; it never turns a schedule on or off.</summary>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="after">Failed runs that turn it off, 0–1000 (0 never); null takes the host's value.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>The state after the write, Validation outside 0–1000, or NotFound for an unknown pipeline.</returns>
    public async Task<Result<PipelineAutoOffState>> SetAfterAsync(Guid pipelineId, int? after, CancellationToken ct = default)
    {
        if (after is < 0 or > MaxAfter)
            return Result<PipelineAutoOffState>.Fail(AppErrorFactory.Validation($"The count must be between 0 and {MaxAfter}."));

        await using (NpgsqlConnection connection = await database.OpenConnectionAsync(ct))
        {
            if (await connection.ExecuteAsync(null, "UPDATE scfd.pipelines SET auto_off_after=@after WHERE id=@pipeline", ct,
                ("after", after), ("pipeline", pipelineId)) == 0)
                return Result<PipelineAutoOffState>.Fail(RegistrationErrors.PipelineNotFound(pipelineId));
        }

        return await ReadAsync(pipelineId, ct);
    }

    [LoggerMessage(EventId = 1018, Level = LogLevel.Warning, Message = "Pipeline {PipelineId} turned its {WorkTypes} schedules off "
        + "after {FailureCount} failed runs in a row; run {FailedRunId} ended {FetchOutcomeType}")]
    private partial void LogSchedulesTurnedOff(Guid pipelineId, string workTypes, int failureCount, Guid failedRunId, string? fetchOutcomeType);
}

/// <summary>Represents a pipeline's automatic schedule turn-off state.</summary>
/// <param name="After">The failed runs in a row that turn its collecting schedules off; <c>0</c> never does.</param>
/// <param name="IsFromDefault">Whether <paramref name="After"/> is the host's value, the pipeline having none.</param>
/// <param name="Failures">The failed runs in a row so far.</param>
/// <param name="Off">The turn-off in force, or null when there is none.</param>
public sealed record PipelineAutoOffState(int After, bool IsFromDefault, int Failures, PipelineAutoOffModel? Off);
