using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using ClaimPoolType = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.ClaimPoolType;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Claims one due work item under row locks with a fenced owner, or fails an item that cannot run.</summary>
internal sealed partial class WorkClaimer(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IOptions<ScfdEngineOptions> options,
    IOptions<SourceFetchOptions> fetching,
    PipelineAutoOff autoOff,
    EligibleContentSources eligible,
    IUtcClock clock,
    ILogger<WorkClaimer> logger)
{
    /// <summary>Holds the maximum number of counted claims per work item.</summary>
    internal const int MaxAttemptsPerItem = 5;

    /// <summary>Holds the maximum number of failed work items per claim call.</summary>
    private const int MaxFailedClaimsPerCall = 20;

    // A run r of an active pipeline p whose source s this host loaded and the instance keeps on.
    private const string RunCanWork = $"""
        r.status IN ('queued','running','paused')
          AND (r.status<>'paused' OR (r.type IN ('capture','sweep') AND r.fetch_outcome_type='rate_limited'))
          AND NOT r.is_cancellation_requested AND p.status='active' AND p.content_source_id=ANY(@eligible)
          AND (s.status='active' OR (s.status='paused' AND r.status IN ('running','paused')))
          AND NOT {CatalogGate.ContentSourceOff}
        """;

    private const string LaneIsOpen = "(h.paused_until IS NULL OR h.paused_until<=@now)";

    // A host refuses a start further away than a fetch may wait, so its item stays queued and holds no worker slot.
    private const string HostIsOpen = "COALESCE(GREATEST(hs.paused_until,hs.retry_after_until),@now)<=@now AND hs.next_allowed_at<=@reachable";

    // The pools' own rules: what a run r may still claim, and whether its lane h is free for it.
    private const string SharedRun = "COALESCE((r.frozen->'stage'->>'parallel')::int,1)<=1";

    private const string SharedLane = """
        NOT EXISTS(SELECT 1 FROM scfd.work_item busy JOIN scfd.runs busy_run ON busy_run.id=busy.run_id
            WHERE busy.host_key=h.host_key AND busy.lane=h.lane AND busy.state='running' AND busy.lease_until>@now
            AND COALESCE((busy_run.frozen->'stage'->>'parallel')::int,1)<=1)
        """;

    private const string ParallelRun = """
        COALESCE((r.frozen->'stage'->>'parallel')::int,1)>1
          AND (SELECT count(*) FROM scfd.work_item busy WHERE busy.run_id=r.id
            AND busy.state='running' AND busy.lease_until>@now)<(r.frozen->'stage'->>'parallel')::int
        """;

    /// <summary>Holds the shared pool's claim.</summary>
    internal static readonly string SharedClaimSql = ClaimSql($"{SharedRun} AND {SharedLane}");

    /// <summary>Holds the parallel pool's claim.</summary>
    internal static readonly string ParallelClaimSql = ClaimSql(ParallelRun);

    private static string ClaimSql(string poolRule) => $"""
        SELECT w.id,w.run_id,w.pipeline_id,w.step,w.lane,w.host_key,w.target,w.payload,w.attempts,w.plan_ref,r.frozen,
          (SELECT count(*)::int FROM scfd.step_attempts ga
           WHERE ga.work_item_id=w.id AND (ga.outcome='rate_limited' AND ga.http_status IS NULL OR ga.outcome='fetch_timeout')),
          r.type,p.content_source_id
        FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id
        JOIN scfd.pipelines p ON p.id=w.pipeline_id JOIN scfd.content_source_settings s ON s.content_source_id=p.content_source_id
        JOIN scfd.host_lane h ON h.host_key=w.host_key AND h.lane=w.lane
        JOIN scfd.host_state hs ON hs.host_key=w.host_key
        WHERE w.run_id=ANY(@runs) AND w.host_key||' '||w.lane=ANY(@lanes)
          AND (w.state='queued' OR (w.state='running' AND w.lease_until<=@now))
          AND w.due_at<=@now AND w.not_before<=@now
          AND {RunCanWork}
          AND (r.status<>'paused' OR (w.state='queued' AND w.outcome='rate_limited'))
          AND {LaneIsOpen}
          AND (r.type='post_content_processing' OR {HostIsOpen})
          AND (w.plan_ref->'requirements'->>'shouldQueueAtHostPace' IS DISTINCT FROM 'true' OR hs.next_allowed_at<=@now)
          AND {poolRule}
        ORDER BY w.priority DESC,w.due_at,w.id LIMIT 1 FOR NO KEY UPDATE OF r,w,h SKIP LOCKED
        """;

    /// <summary>Claims one due item from a pool, or returns null when no lane of it can work.</summary>
    /// <remarks>Fails an item that cannot run in the claim's own transaction, then claims the next due one.</remarks>
    internal async Task<WorkClaim?> ClaimAsync(ClaimPoolType pool, CancellationToken ct)
    {
        Guid[] loaded = [.. eligible.Ids];

        if (loaded.Length == 0)
            return null;

        // An item failed here is no longer claimable, so each pass reaches the item behind it.
        for (int failed = 0; failed < MaxFailedClaimsPerCall; failed++)
        {
            (WorkClaim? claim, bool hasFailedOne) = await TryClaimAsync(pool, loaded, ct);
            if (!hasFailedOne)
                return claim;
        }

        return null;
    }

    /// <summary>Claims the first due item of a pool, or fails it when it cannot run; tells which happened.</summary>
    private async Task<(WorkClaim? Claim, bool HasFailedOne)> TryClaimAsync(ClaimPoolType pool, Guid[] loaded, CancellationToken ct)
    {
        DateTimeOffset now = clock.UtcNow;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        (Guid[] runs, string[] lanes) = await ReadOpenAsync(connection, transaction, pool, loaded, now, fetching.Value.MaximumStartWait, ct);

        if (runs.Length == 0 || lanes.Length == 0)
            return (null, false);

        // Without a sort the plan takes the queue in claim order from ix_work_item_open and stops at the first item that fits.
        await using NpgsqlCommand command = connection.Command(transaction,
            $"""
            SET LOCAL enable_sort=off;
            {(pool == ClaimPoolType.Shared ? SharedClaimSql : ParallelClaimSql)};
            SET LOCAL enable_sort TO DEFAULT
            """, ("now", now), ("reachable", now + fetching.Value.MaximumStartWait), ("eligible", loaded), ("runs", runs), ("lanes", lanes));
        WorkClaim? claim = null;
        string? unrunnable = null;
        StepItem item;
        WorkType? type;
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct))
                return (null, false);

            type = SnakeCaseEnum<WorkType>.ReadStored(reader.GetString(12));
            item = new StepItem
            {
                WorkItemId = reader.GetGuid(0), RunId = reader.GetGuid(1), PipelineId = reader.GetGuid(2),
                ContentSourceId = reader.GetGuid(13), StepKey = reader.GetString(3), Lane = reader.GetString(4), HostKey = reader.GetString(5),
                Target = reader.GetString(6), Payload = reader.IsDBNull(7) ? null : JsonSerializer.Deserialize<JsonElement>(reader.GetString(7)),
                Attempt = reader.GetInt32(8),
            };
            // A gated resume or a refused start made no request; an item that really timed out is never claimed again.
            int counted = item.Attempt - reader.GetInt32(11);
            Exception? failure;

            if (counted >= MaxAttemptsPerItem)
                unrunnable = $"The item was claimed {counted} times without finishing; it is not claimed again.";
            else if ((failure = Read(reader.GetString(10), out FrozenRun? frozen)) is not null
                     || frozen is not { Pipeline: not null, ContentSource: not null })
                unrunnable = Unreadable("The run's frozen settings", failure);
            else if ((failure = Read(reader.GetString(9), out ResolvedPlan? plan)) is not null || plan is null)
                unrunnable = Unreadable("The item's step plan", failure);
            else
                claim = new WorkClaim(item, frozen, plan, RandomNumberGenerator.GetHexString(32, lowercase: true));
        }

        if (claim is null)
        {
            string? verdict = await FailUnrunnableAsync(connection, transaction, item, type, unrunnable!, now, ct);
            await transaction.CommitAsync(ct);
            LogWorkItemFailed(item.WorkItemId, item.RunId, unrunnable);
            // After the commit, as a run's own completion does, and with this claim's connection given back.
            await connection.CloseAsync();
            if (verdict == "failed")
                await autoOff.AfterFailedRunAsync(item.PipelineId, ct);

            return (null, true);
        }

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.work_item SET state='running',attempts=attempts+1,lease_owner=@owner,lease_until=@until,
              outcome=NULL,last_error=NULL WHERE id=@id;
            UPDATE scfd.runs SET status='running',started_at=coalesce(started_at,@now),stage=@step,
              fetch_outcome_type=CASE WHEN status='paused' THEN NULL ELSE fetch_outcome_type END,
              message=CASE WHEN status='paused' THEN NULL ELSE message END WHERE id=@run;
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message='Worker lease expired.'
              WHERE work_item_id=@id AND finished_at IS NULL;
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at) VALUES(@run,@id,@attempt,@now)
            """, ct, ("id", claim.Item.WorkItemId), ("owner", claim.Owner), ("until", now + options.Value.LeaseDuration),
            ("run", claim.Item.RunId), ("now", now), ("step", claim.Item.StepKey), ("attempt", claim.Item.Attempt+1));
        await transaction.CommitAsync(ct);

        return (claim, false);
    }

    /// <summary>Reads the runs of a pool that can work now and the open lanes with unfinished work.</summary>
    /// <remarks>Without either no item can be claimed, and the claim would read the whole queue to find that.</remarks>
    private static async Task<(Guid[] Runs, string[] Lanes)> ReadOpenAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        ClaimPoolType pool, Guid[] loaded, DateTimeOffset now, TimeSpan startWait, CancellationToken ct)
    {
        bool isShared = pool == ClaimPoolType.Shared;
        await using NpgsqlCommand command = connection.Command(transaction,
            $"""
            SELECT ARRAY(
                SELECT r.id FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
                JOIN scfd.content_source_settings s ON s.content_source_id=p.content_source_id
                WHERE {RunCanWork} AND {(isShared ? SharedRun : ParallelRun)}),
              ARRAY(
                SELECT h.host_key||' '||h.lane FROM scfd.host_lane h JOIN scfd.host_state hs ON hs.host_key=h.host_key
                WHERE {LaneIsOpen} AND (h.lane=@process OR {HostIsOpen}){(isShared ? " AND " + SharedLane : "")}
                  AND (EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.host_key=h.host_key AND w.lane=h.lane AND w.state='queued')
                    OR EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.host_key=h.host_key AND w.lane=h.lane AND w.state='running' AND w.lease_until<=@now)))
            """, ("now", now), ("reachable", now + startWait), ("eligible", loaded), ("process", PostgresProcessingRepository.Step));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return (reader.GetFieldValue<Guid[]>(0), reader.GetFieldValue<string[]>(1));
    }

    /// <summary>Reads a stored JSON document, or returns why it does not read.</summary>
    private static Exception? Read<T>(string json, out T? value) where T : class
    {
        try
        {
            value = JsonSerializer.Deserialize<T>(json, JsonOptionsConstants.Default);
            return null;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            value = null;
            return error;
        }
    }

    /// <summary>Says which stored document did not read and why, by the exception's type and JSON path only.</summary>
    private static string Unreadable(string what, Exception? error) => error switch
    {
        JsonException { Path: { Length: > 0 } path } => $"{what} could not be read ({error.GetType().Name} at {path}).",
        not null => $"{what} could not be read ({error.GetType().Name}).",
        null => $"{what} could not be read (the document is incomplete).",
    };

    /// <summary>Fails an item that cannot run and finishes its run if none is left; returns the verdict then.</summary>
    /// <remarks>Its target is released as after a failed read, so the next run neither picks it first nor loses it.</remarks>
    private static async Task<string?> FailUnrunnableAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, StepItem item,
        WorkType? type, string message, DateTimeOffset now, CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message='Worker lease expired.'
              WHERE work_item_id=@id AND finished_at IS NULL;
            UPDATE scfd.work_item SET state='failed',outcome=NULL,last_error=@message,finished_at=@now,lease_owner=NULL,lease_until=NULL
              WHERE id=@id;
            UPDATE scfd.runs SET failed=failed+1,message=@message WHERE id=@run
            """, ct, ("id", item.WorkItemId), ("run", item.RunId), ("now", now), ("message", message));
        if (type == WorkType.PostPreviewCapture)
            await PostgresDiscoveryRepository.CompletePageAsync(connection, transaction, item, now, ct);
        else if (type == WorkType.PostFollowUpCapture)
            await PostgresDiscoveryRepository.CompleteDetailAsync(connection, transaction, item, FetchOutcomeType.UnexpectedContent, null, now, null, ct);
        else if (type is WorkType.Check or WorkType.Refresh && PostgresDiscoveryRepository.PayloadId(item, "linkId") is { } link)
            await PostgresLinkRepository.RecordFailedCheckAsync(connection, transaction, link, now, ct);

        return await PostgresRunRepository.FinishAsync(connection, transaction, item.RunId, now, ct);
    }

    [LoggerMessage(EventId = 1013, Level = LogLevel.Warning, Message = "Work item {WorkItemId} in run {RunId} failed at its claim: {Reason}")]
    private partial void LogWorkItemFailed(Guid workItemId, Guid runId, string? reason);
}
