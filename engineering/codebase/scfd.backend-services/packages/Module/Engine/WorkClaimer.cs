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

/// <summary>Claims one due item under row locks with a fenced owner, or ends one that needs no claim.</summary>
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

    /// <summary>Holds the maximum number of work items one claim call passes without claiming them.</summary>
    private const int MaxPassedItemsPerCall = 20;

    // A run r of an active pipeline p whose source s this host loaded and the instance keeps on.
    private const string RunCanWork = $"""
        r.status IN ('queued','running','paused')
          AND (r.status<>'paused' OR (r.type IN ('capture','sweep') AND r.fetch_outcome_type='rate_limited'))
          AND NOT r.is_cancellation_requested AND p.status='active' AND p.content_source_id=ANY(@eligible)
          AND s.status='active'
          AND NOT {CatalogGate.ContentSourceOff}
        """;

    private const string LaneIsOpen = "(h.paused_until IS NULL OR h.paused_until<=@now)";

    // A host refuses a start further away than a fetch may wait, so its item stays queued and holds no worker slot.
    private const string HostIsOpen = "COALESCE(GREATEST(hs.paused_until,hs.retry_after_until),@now)<=@now AND hs.next_allowed_at<=@reachable";

    // The pools' own rules: what a run r may still claim, and whether its lane h is free for it.
    private static readonly string SharedRun = $"""
        {ParallelFetches("r")}<=1
          AND NOT EXISTS(SELECT 1 FROM scfd.work_item busy WHERE busy.run_id=r.id AND busy.state='running' AND busy.lease_until>@now)
        """;

    private static readonly string SharedLane = $"""
        NOT EXISTS(SELECT 1 FROM scfd.work_item busy JOIN scfd.runs busy_run ON busy_run.id=busy.run_id
            WHERE busy.host_key=h.host_key AND busy.lane=h.lane AND busy.state='running' AND busy.lease_until>@now
            AND {ParallelFetches("busy_run")}<=1)
        """;

    private static readonly string SharedRule = $"{SharedRun} AND {SharedLane}";

    // Each running item is about to spend a request, so the last of a run's budget is not claimed twice; one may always run.
    private static readonly string ParallelRun = $"""
        {ParallelFetches("r")}>1
          AND (SELECT count(*) FROM scfd.work_item busy WHERE busy.run_id=r.id
            AND busy.state='running' AND busy.lease_until>@now)<LEAST({ParallelFetches("r")},GREATEST(1,{MaxRequests}-r.requests))
        """;

    /// <summary>Holds the shared pool's claim.</summary>
    internal static readonly string SharedClaimSql = ClaimSql(SharedRule);

    /// <summary>Holds the parallel pool's claim.</summary>
    internal static readonly string ParallelClaimSql = ClaimSql(ParallelRun);

    // The request budget a run r froze, or the host's when it froze none.
    private const string MaxRequests =
        "CASE WHEN r.frozen->'pipeline'->'limits'->>'maxRequests' ~ '^[0-9]{1,9}$' THEN (r.frozen->'pipeline'->'limits'->>'maxRequests')::int ELSE @requests END";

    // A value that is no small whole number counts as one: a failed cast would stop every claim, not fail one item.
    private static string ParallelFetches(string run) =>
        $"CASE WHEN {run}.frozen->'stage'->>'parallel' ~ '^[0-9]{{1,4}}$' THEN ({run}.frozen->'stage'->>'parallel')::int ELSE 1 END";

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
    /// <remarks>Ends an item that cannot run or needs no request in its transaction, then claims the next due one.</remarks>
    internal async Task<WorkClaim?> ClaimAsync(ClaimPoolType pool, CancellationToken ct)
    {
        Guid[] loaded = [.. eligible.Ids];

        if (loaded.Length == 0)
            return null;

        // An item ended here is no longer claimable, nor is one whose limit another worker filled: each pass reaches the next.
        for (int count = 0; count < MaxPassedItemsPerCall; count++)
        {
            (WorkClaim? claim, StepItem? passed, string? verdict) = await TryClaimAsync(pool, loaded, ct);
            if (passed is null)
                return claim;

            // After the commit, as a run's own completion does, and with the claim's connection given back.
            if (verdict == "failed")
                await autoOff.AfterFailedRunAsync(passed.PipelineId, ct);
        }

        return null;
    }

    /// <summary>Claims the first due item of a pool, or ends it without a claim.</summary>
    /// <returns>The claim, or the item it passed with the verdict of the run it ended; none when nothing is due.</returns>
    private async Task<(WorkClaim? Claim, StepItem? Passed, string? Verdict)> TryClaimAsync(ClaimPoolType pool, Guid[] loaded, CancellationToken ct)
    {
        DateTimeOffset now = clock.UtcNow;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        (Guid[] runs, string[] lanes) = await ReadOpenAsync(connection, transaction, pool, loaded, now, fetching.Value.MaximumStartWait, ct);

        if (runs.Length == 0 || lanes.Length == 0)
            return (null, null, null);

        // Without a sort the plan takes the queue in claim order from ix_work_item_open and stops at the first item that fits.
        await using NpgsqlCommand command = connection.Command(transaction,
            $"""
            SET LOCAL enable_sort=off;
            {(pool == ClaimPoolType.Shared ? SharedClaimSql : ParallelClaimSql)};
            SET LOCAL enable_sort TO DEFAULT
            """, ("now", now), ("reachable", now + fetching.Value.MaximumStartWait), ("eligible", loaded), ("runs", runs), ("lanes", lanes),
            ("requests", options.Value.MaxRequests));
        WorkClaim? claim = null;
        string? unrunnable = null;
        StepItem item;
        WorkType? type;
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct))
                return (null, null, null);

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

        string? overtaken = claim is null ? null : await ReadOvertakenAsync(connection, transaction, item, type, ct);

        if (claim is null || overtaken is not null)
        {
            string? verdict = overtaken is null
                ? await FailUnrunnableAsync(connection, transaction, item, unrunnable!, now, ct)
                : await FinishUnreadAsync(connection, transaction, item, overtaken, now, ct);
            await transaction.CommitAsync(ct);
            if (overtaken is null)
            {
                LogWorkItemFailed(item.WorkItemId, item.RunId, unrunnable);
                await ReleaseTargetAsync(connection, item, type, now, ct);
            }

            return (null, item, verdict);
        }

        // The claim read its limit before it took the locks; a claim that committed in between counts only now.
        if (!await FitsAsync(connection, transaction, pool, item, now, ct))
            return (null, item, null);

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

        return (claim, null, null);
    }

    /// <summary>Reads the runs of a pool that can work now and the open lanes with unfinished work.</summary>
    /// <remarks>Without either no item can be claimed, and the claim would read the whole queue to find that.</remarks>
    private async Task<(Guid[] Runs, string[] Lanes)> ReadOpenAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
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
            """, ("now", now), ("reachable", now + startWait), ("eligible", loaded), ("process", PostgresProcessingRepository.Step),
            ("requests", options.Value.MaxRequests));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return (reader.GetFieldValue<Guid[]>(0), reader.GetFieldValue<string[]>(1));
    }

    /// <summary>Tells whether the pool's limit still has room for an item whose run and lane are locked.</summary>
    private async Task<bool> FitsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, ClaimPoolType pool, StepItem item,
        DateTimeOffset now, CancellationToken ct) =>
        await connection.ScalarAsync(transaction, $"""
            SELECT 1 FROM scfd.runs r CROSS JOIN scfd.host_lane h
            WHERE r.id=@run AND h.host_key=@host AND h.lane=@lane AND {(pool == ClaimPoolType.Shared ? SharedRule : ParallelRun)}
            """, ct, ("run", item.RunId), ("host", item.HostKey), ("lane", item.Lane), ("now", now),
                ("requests", options.Value.MaxRequests)) is not null;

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

    /// <summary>Says why a claimed item needs no request any more, or null while its page is still to be read.</summary>
    /// <remarks>Another run may read it while this one waits, as under a paused pipeline, which holds nothing.</remarks>
    private static async Task<string?> ReadOvertakenAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, StepItem item,
        WorkType? type, CancellationToken ct)
    {
        if (type == WorkType.Check && PostgresDiscoveryRepository.PayloadId(item, "linkId") is { } link)
            return await connection.ScalarAsync(transaction, """
                SELECT 1 FROM scfd.link_schedule s JOIN scfd.work_item w ON w.id=@item
                WHERE s.link_id=@link AND s.last_checked_at>w.created_at
                """, ct, ("item", item.WorkItemId), ("link", link)) is null
                    ? null : "The link was checked after this item was queued; nothing was requested.";

        // A follow-up's listing stays its run's until a read releases it or another run takes it.
        if (type == WorkType.PostFollowUpCapture && PostgresDiscoveryRepository.PayloadId(item, "discoveryId") is { } listing)
            return await connection.ScalarAsync(transaction,
                "SELECT 1 FROM scfd.discoveries WHERE id=@listing AND reserved_run_id IS DISTINCT FROM @run",
                ct, ("listing", listing), ("run", item.RunId)) is null
                    ? null : "Another run took this listing over; nothing was requested.";

        return null;
    }

    /// <summary>Ends an item that needs no request as done and finishes its run if none is left.</summary>
    private static async Task<string?> FinishUnreadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, StepItem item,
        string message, DateTimeOffset now, CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message='Worker lease expired.'
              WHERE work_item_id=@id AND finished_at IS NULL;
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at,finished_at,outcome,message)
              VALUES(@run,@id,@attempt,@now,@now,'ok',@message);
            UPDATE scfd.work_item SET state='done',attempts=@attempt,outcome='ok',last_error=NULL,finished_at=@now,
              lease_owner=NULL,lease_until=NULL WHERE id=@id
            """, ct, ("id", item.WorkItemId), ("run", item.RunId), ("attempt", item.Attempt+1), ("now", now), ("message", message));

        return await PostgresRunRepository.FinishAsync(connection, transaction, item.RunId, now, ct);
    }

    /// <summary>Fails an item that cannot run and finishes its run if none is left; returns the verdict then.</summary>
    private static async Task<string?> FailUnrunnableAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, StepItem item,
        string message, DateTimeOffset now, CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message='Worker lease expired.'
              WHERE work_item_id=@id AND finished_at IS NULL;
            UPDATE scfd.work_item SET state='failed',outcome=NULL,last_error=@message,finished_at=@now,lease_owner=NULL,lease_until=NULL
              WHERE id=@id;
            UPDATE scfd.runs SET failed=failed+1,message=@message WHERE id=@run
            """, ct, ("id", item.WorkItemId), ("run", item.RunId), ("now", now), ("message", message));

        return await PostgresRunRepository.FinishAsync(connection, transaction, item.RunId, now, ct);
    }

    /// <summary>Releases a failed item's target as after a failed read, so it is neither picked first next nor lost.</summary>
    /// <remarks>Call it after the failure's commit: a page listing the same ad holds the listing and wants the lane.</remarks>
    private static async Task ReleaseTargetAsync(NpgsqlConnection connection, StepItem item, WorkType? type, DateTimeOffset now,
        CancellationToken ct)
    {
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        if (type == WorkType.PostPreviewCapture)
            await PostgresDiscoveryRepository.CompletePageAsync(connection, transaction, item, now, ct);
        else if (type == WorkType.PostFollowUpCapture)
            await PostgresDiscoveryRepository.CompleteDetailAsync(connection, transaction, item, FetchOutcomeType.UnexpectedContent, null, now, null, ct);
        else if (type is WorkType.Check or WorkType.Refresh && PostgresDiscoveryRepository.PayloadId(item, "linkId") is { } link)
            await PostgresLinkRepository.RecordFailedCheckAsync(connection, transaction, link, now, ct);

        await transaction.CommitAsync(ct);
    }

    [LoggerMessage(EventId = 1013, Level = LogLevel.Warning, Message = "Work item {WorkItemId} in run {RunId} failed at its claim: {Reason}")]
    private partial void LogWorkItemFailed(Guid workItemId, Guid runId, string? reason);
}
