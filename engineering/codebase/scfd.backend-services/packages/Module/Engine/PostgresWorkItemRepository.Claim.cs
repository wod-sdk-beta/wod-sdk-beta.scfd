using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using ClaimPoolType = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.ClaimPoolType;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Accesses work items and their step attempts, with the run counters written beside them.</summary>
internal static partial class PostgresWorkItemRepository
{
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

    // An item w a host had no broker for goes to a host that has one first; the others wait as long again.
    private const string HasItsTurn = "(w.outcome IS DISTINCT FROM 'capability_unavailable' OR w.not_before<=@yielded "
        + "OR (r.frozen->>'adapterKey')||' '||w.step=ANY(@steps))";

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
           WHERE ga.work_item_id=w.id AND (ga.outcome='rate_limited' AND ga.http_status IS NULL OR ga.outcome IN ('fetch_timeout','capability_unavailable'))),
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
          AND {HasItsTurn}
          AND {LaneIsOpen}
          AND (r.type='post_content_processing' OR {HostIsOpen})
          AND (w.plan_ref->'requirements'->>'shouldQueueAtHostPace' IS DISTINCT FROM 'true' OR hs.next_allowed_at<=@now)
          AND {poolRule}
        ORDER BY w.priority DESC,w.due_at,w.id LIMIT 1 FOR NO KEY UPDATE OF r,w,h SKIP LOCKED
        """;

    /// <summary>Reads the runs of a pool that can work now and the open lanes with unfinished work.</summary>
    /// <remarks>Without either no item can be claimed, and the claim would read the whole queue to find that.</remarks>
    internal static async Task<(Guid[] Runs, string[] Lanes)> ReadOpenAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ClaimPoolType pool,
        Guid[] loaded,
        DateTimeOffset now,
        TimeSpan startWait,
        int maxRequests,
        CancellationToken ct)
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
            ("requests", maxRequests));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return (reader.GetFieldValue<Guid[]>(0), reader.GetFieldValue<string[]>(1));
    }

    /// <summary>Locks a pool's first due item with its run and lane and reads it; null when none fits.</summary>
    internal static async Task<DueItem?> LockNextDueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ClaimPoolType pool,
        Guid[] loaded,
        Guid[] runs,
        string[] lanes,
        string[] steps,
        DateTimeOffset now,
        TimeSpan startWait,
        int maxRequests,
        CancellationToken ct)
    {
        // Without a sort the plan takes the queue in claim order from ix_work_item_open and stops at the first item that fits.
        await using NpgsqlCommand command = connection.Command(transaction,
            $"""
            SET LOCAL enable_sort=off;
            {(pool == ClaimPoolType.Shared ? SharedClaimSql : ParallelClaimSql)};
            SET LOCAL enable_sort TO DEFAULT
            """, ("now", now), ("reachable", now + startWait), ("eligible", loaded), ("runs", runs), ("lanes", lanes),
            ("requests", maxRequests), ("steps", steps), ("yielded", now - WorkExecutor.BrokerRetry));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        WorkType? type = SnakeCaseEnum<WorkType>.ReadStored(reader.GetString(12));
        var item = new StepItem
        {
            WorkItemId = reader.GetGuid(0), RunId = reader.GetGuid(1), PipelineId = reader.GetGuid(2),
            ContentSourceId = reader.GetGuid(13), StepKey = reader.GetString(3), Lane = reader.GetString(4), HostKey = reader.GetString(5),
            Target = reader.GetString(6), Payload = reader.IsDBNull(7) ? null : StoreJson.Deserialize<JsonElement>(reader, 7, JsonSerializerOptions.Default),
            Attempt = reader.GetInt32(8),
        };

        return new DueItem(item, type, reader.GetInt32(11), reader.GetFieldValue<byte[]>(10), reader.GetFieldValue<byte[]>(9));
    }

    /// <summary>Reads what a locked run spent, one request per other item under way; null when the pool is full.</summary>
    internal static async Task<int?> ReadSpentAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ClaimPoolType pool,
        StepItem item,
        DateTimeOffset now,
        int maxRequests,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, $"""
            SELECT r.requests+(SELECT count(*)::int FROM scfd.work_item busy WHERE busy.run_id=r.id AND busy.state='running' AND busy.lease_until>@now)
            FROM scfd.runs r CROSS JOIN scfd.host_lane h
            WHERE r.id=@run AND h.host_key=@host AND h.lane=@lane AND {(pool == ClaimPoolType.Shared ? SharedRule : ParallelRun)}
            """, ct, ("run", item.RunId), ("host", item.HostKey), ("lane", item.Lane), ("now", now),
                ("requests", maxRequests)) as int?;

    /// <summary>Leases a claimed item, starts its run and opens its attempt, closing one an expired lease left.</summary>
    internal static async Task StartAttemptAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        DateTimeOffset now,
        DateTimeOffset leaseUntil,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.work_item SET state='running',attempts=attempts+1,lease_owner=@owner,lease_until=@until,
              outcome=NULL,last_error=NULL WHERE id=@id;
            UPDATE scfd.runs SET status='running',started_at=coalesce(started_at,@now),stage=@step,
              fetch_outcome_type=CASE WHEN status='paused' THEN NULL ELSE fetch_outcome_type END,
              message=CASE WHEN status='paused' THEN NULL ELSE message END,
              message_key=CASE WHEN status='paused' THEN NULL ELSE message_key END,
              message_args=CASE WHEN status='paused' THEN NULL ELSE message_args END WHERE id=@run;
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message=@expired,message_key=@expiredKey,message_args=NULL
              WHERE work_item_id=@id AND finished_at IS NULL;
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at) VALUES(@run,@id,@attempt,@now)
            """, ct, ("id", claim.Item.WorkItemId), ("owner", claim.Owner), ("until", leaseUntil),
            ("run", claim.Item.RunId), ("now", now), ("step", claim.Item.StepKey), ("attempt", claim.Item.Attempt+1),
            ("expired", RunStepTexts.LeaseExpired.Text), ("expiredKey", RunStepTexts.LeaseExpired.Key));

    /// <summary>Ends an item as done without a request, with an attempt that says why.</summary>
    internal static async Task EndUnreadAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        LocalizableText message,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var sentence = StoredSentence.Columns(message);

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message=@expired,message_key=@expiredKey,message_args=NULL
              WHERE work_item_id=@id AND finished_at IS NULL;
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at,finished_at,outcome,message,message_key,message_args)
              VALUES(@run,@id,@attempt,@now,@now,'ok',@message,@key,@args::jsonb);
            UPDATE scfd.work_item SET state='done',attempts=@attempt,outcome='ok',last_error=NULL,finished_at=@now,
              lease_owner=NULL,lease_until=NULL WHERE id=@id
            """, ct, ("id", item.WorkItemId), ("run", item.RunId), ("attempt", item.Attempt+1), ("now", now), ("message", message.Text), ("key", sentence.Key),
            ("args", sentence.Arguments), ("expired", RunStepTexts.LeaseExpired.Text), ("expiredKey", RunStepTexts.LeaseExpired.Key));
    }

    /// <summary>Fails an item without a claim, closes its open attempt and counts it failed on its run.</summary>
    internal static async Task FailUnclaimedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        LocalizableText message,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var sentence = StoredSentence.Columns(message);

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message=@expired,message_key=@expiredKey,message_args=NULL
              WHERE work_item_id=@id AND finished_at IS NULL;
            UPDATE scfd.work_item SET state='failed',outcome=NULL,last_error=@message,finished_at=@now,lease_owner=NULL,lease_until=NULL
              WHERE id=@id;
            UPDATE scfd.runs SET failed=failed+1,message=@message,message_key=@key,message_args=@args::jsonb WHERE id=@run
            """, ct, ("id", item.WorkItemId), ("run", item.RunId), ("now", now), ("message", message.Text), ("key", sentence.Key),
            ("args", sentence.Arguments), ("expired", RunStepTexts.LeaseExpired.Text), ("expiredKey", RunStepTexts.LeaseExpired.Key));
    }

    /// <summary>Represents a due item a claim has locked, with what it needs to judge it.</summary>
    /// <param name="Item">The item, with its attempts before this claim.</param>
    /// <param name="Type">The run's kind.</param>
    /// <param name="UncountedAttempts">The attempts that asked for nothing and count toward no limit.</param>
    /// <param name="Frozen">The run's frozen settings as JSON.</param>
    /// <param name="Plan">The item's step plan as JSON.</param>
    internal sealed record DueItem(
        StepItem Item,
        WorkType? Type,
        int UncountedAttempts,
        byte[] Frozen,
        byte[] Plan);
}
