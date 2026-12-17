using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using ClaimPoolType = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.ClaimPoolType;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Claims one due work item under row locks with a fenced owner, or fails an item that cannot run.</summary>
internal sealed class WorkClaimer(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IOptions<ScfdEngineOptions> options,
    PipelineAutoOff autoOff,
    EligibleContentSources eligible,
    TimeProvider clock,
    ILogger<WorkClaimer> logger)
{
    /// <summary>Holds the maximum number of counted claims per work item.</summary>
    internal const int MaxAttemptsPerItem = 5;

    /// <summary>Holds the maximum number of failed work items per claim call.</summary>
    private const int MaxFailedClaimsPerCall = 20;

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
        DateTimeOffset now = clock.GetUtcNow();
        string poolRule = pool == ClaimPoolType.Shared
            ? """
              AND COALESCE((r.frozen->'stage'->>'parallel')::int,1)<=1
              AND NOT EXISTS(SELECT 1 FROM scfd.work_item busy JOIN scfd.runs busy_run ON busy_run.id=busy.run_id
                WHERE busy.host_key=w.host_key AND busy.lane=w.lane
                AND busy.state='running' AND busy.lease_until>@now
                AND COALESCE((busy_run.frozen->'stage'->>'parallel')::int,1)<=1)
              """
            : """
              AND COALESCE((r.frozen->'stage'->>'parallel')::int,1)>1
              AND (SELECT count(*) FROM scfd.work_item busy WHERE busy.run_id=w.run_id
                AND busy.state='running' AND busy.lease_until>@now)<(r.frozen->'stage'->>'parallel')::int
              """;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        await using NpgsqlCommand command = connection.Command(transaction,
            $"""
            SELECT w.id,w.run_id,w.pipeline_id,w.step,w.lane,w.host_key,w.target,w.payload,w.attempts,w.plan_ref,r.frozen,
              (SELECT count(*)::int FROM scfd.step_attempts ga
               WHERE ga.work_item_id=w.id AND ga.outcome='rate_limited' AND ga.http_status IS NULL)
            FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id
            JOIN scfd.pipelines p ON p.id=w.pipeline_id JOIN scfd.content_source_settings s ON s.content_source_id=p.content_source_id
            JOIN scfd.host_lane h ON h.host_key=w.host_key AND h.lane=w.lane
            JOIN scfd.host_state hs ON hs.host_key=w.host_key
            WHERE (w.state='queued' OR (w.state='running' AND w.lease_until<=@now))
              AND w.due_at<=@now AND w.not_before<=@now
              AND (r.status IN ('queued','running') OR (r.status='paused' AND r.type IN ('capture','sweep')
                AND r.fetch_outcome_type='rate_limited' AND w.state='queued' AND w.outcome='rate_limited'))
              AND NOT r.is_cancellation_requested AND p.status='active' AND p.content_source_id=ANY(@eligible)
              AND (s.status='active' OR (s.status='paused' AND r.status IN ('running','paused')))
              AND NOT {CatalogGate.ContentSourceOff}
              AND (h.paused_until IS NULL OR h.paused_until<=@now)
              AND (r.type='post_content_processing' OR COALESCE(GREATEST(hs.paused_until,hs.retry_after_until),@now)<=@now)
              AND (w.plan_ref->'requirements'->>'shouldQueueAtHostPace' IS DISTINCT FROM 'true' OR hs.next_allowed_at<=@now)
              {poolRule}
            ORDER BY w.priority DESC,w.due_at,w.id LIMIT 1 FOR UPDATE OF r,w,h SKIP LOCKED
            """, ("now", now), ("eligible", loaded));
        WorkClaim? claim = null;
        string? unrunnable = null;
        Exception? failure = null;
        Guid itemId;
        Guid runId;
        Guid pipelineId;
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct))
                return (null, false);

            itemId = reader.GetGuid(0);
            runId = reader.GetGuid(1);
            pipelineId = reader.GetGuid(2);
            int attempts = reader.GetInt32(8);
            // A gated rate-limit resume made no request and is unlimited, so it does not count toward the ceiling.
            int counted = attempts - reader.GetInt32(11);

            if (counted >= MaxAttemptsPerItem)
                unrunnable = $"The item was claimed {counted} times without finishing; it is not claimed again.";
            else if ((failure = Read(reader.GetString(10), out FrozenRun? frozen)) is not null
                     || frozen is not { Pipeline: not null, ContentSource: not null })
                unrunnable = Unreadable("The run's frozen settings", failure);
            else if ((failure = Read(reader.GetString(9), out ResolvedPlan? plan)) is not null || plan is null)
                unrunnable = Unreadable("The item's step plan", failure);
            else
            {
                var item = new StepItem
                {
                    WorkItemId = itemId, RunId = runId, PipelineId = pipelineId, 
                    ContentSourceId = frozen.ContentSource.Id, StepKey = reader.GetString(3), Lane = reader.GetString(4), HostKey = reader.GetString(5),
                    Target = reader.GetString(6), Payload = reader.IsDBNull(7) ? null : JsonSerializer.Deserialize<JsonElement>(reader.GetString(7)),
                    Attempt = attempts,
                };
                claim = new WorkClaim(item, frozen, plan, RandomNumberGenerator.GetHexString(32, lowercase: true));
            }
        }

        if (claim is null)
        {
            string? verdict = await FailUnrunnableAsync(connection, transaction, itemId, runId, unrunnable!, now, ct);
            await transaction.CommitAsync(ct);
            logger.LogWarning(failure, "Work item {WorkItemId} in run {RunId} failed at its claim: {Reason}", itemId, runId, unrunnable);
            // After the commit, as a run's own completion does.
            if (verdict == "failed")
                await autoOff.AfterFailedRunAsync(pipelineId, ct);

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
    private static async Task<string?> FailUnrunnableAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid itemId,
        Guid runId, string message, DateTimeOffset now, CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message='Worker lease expired.'
              WHERE work_item_id=@id AND finished_at IS NULL;
            UPDATE scfd.work_item SET state='failed',outcome=NULL,last_error=@message,finished_at=@now,lease_owner=NULL,lease_until=NULL
              WHERE id=@id;
            UPDATE scfd.runs SET failed=failed+1,message=@message WHERE id=@run
            """, ct, ("id", itemId), ("run", runId), ("now", now), ("message", message));
        await using NpgsqlCommand finish = connection.Command(transaction,
            $"""
            UPDATE scfd.runs r SET status=CASE WHEN completion_reason_type IS NOT NULL THEN 'partial'
                WHEN failed=0 THEN 'completed' WHEN captured+unchanged>0 THEN 'partial' ELSE 'failed' END,
              completion_reason_type=coalesce(completion_reason_type,CASE WHEN failed=0 THEN @exhausted ELSE @detailFailures END),
              started_at=coalesce(started_at,@now),finished_at=@now
            WHERE r.id=@run AND NOT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))
            RETURNING {PipelineAutoOff.Verdict}
            """, ("run", runId), ("now", now), ("exhausted", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.Exhausted)),
            ("detailFailures", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.DetailFailures)));

        return await finish.ExecuteScalarAsync(ct) as string;
    }
}
