using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Writes a claim's result under the run and item fences, backs a refusing lane off and finishes the run.</summary>
internal sealed class WorkCompletion(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IPostBroker posts,
    IOptions<ScfdEngineOptions> options,
    TimeProvider clock)
{
    private const int MaxRateLimitResumesPerItem = 3;

    /// <returns>True only when this call wrote the run's terminal status and the run's verdict is failed.</returns>
    internal async Task<bool> CompleteAsync(
        WorkClaim claim,
        StepResult result,
        IReadOnlyList<(Capture Capture, PostEnvelope Envelope)> readings,
        JsonElement? processingOutput,
        int? httpStatus,
        StepTrace trace,
        int? storeOperation,
        CancellationToken ct, bool retryProcessing, bool resumableCapture)
    {
        DateTimeOffset now = clock.GetUtcNow();
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        // Lock the run before its claim, as cancellation does; a cancelled or expired result writes nothing.
        await using (NpgsqlCommand fence = connection.Command(transaction,
            """
            SELECT r.id FROM scfd.runs r WHERE r.id=@run AND r.status IN ('queued','running')
              AND NOT r.is_cancellation_requested FOR UPDATE
            """, ("run", claim.Item.RunId)))
        {
            if (await fence.ExecuteScalarAsync(ct) is not Guid)
                return false;
        }

        await using (NpgsqlCommand fence = connection.Command(transaction,
            """
            SELECT id FROM scfd.work_item WHERE id=@id AND state='running' AND lease_owner=@owner
              AND lease_until>@now FOR UPDATE
            """, ("id", claim.Item.WorkItemId), ("owner", claim.Owner), ("now", now)))
        {
            if (await fence.ExecuteScalarAsync(ct) is not Guid)
                return false;
        }

        RunReasonType? limit = await LimitAsync(connection, transaction, claim, now, ct, resumableCapture);
        bool withinLimits = limit is null;
        int captured = 0;
        int created = 0;
        int unchanged = 0;
        Guid? detailLink = null;
        var savedKeys = new HashSet<string>(StringComparer.Ordinal);
        if (limit is null && result.OutcomeType == FetchOutcomeType.Ok)
        {
            await using NpgsqlCommand count = connection.Command(transaction,
                "SELECT captured+unchanged FROM scfd.runs WHERE id=@run", ("run", claim.Item.RunId));
            int used = (int)(await count.ExecuteScalarAsync(ct))!;
            int remaining = claim.Frozen.Type == WorkType.PostPreviewCapture ? readings.Count
                : Math.Max(0, (claim.Frozen.Pipeline.Limits.MaxItems ?? options.Value.MaxItems) - used);
            foreach ((Capture capture, PostEnvelope envelope) in readings.Take(remaining))
            {
                Result<CaptureSaveResult> saved = await posts.SaveCaptureAsync(claim.Item.PostSourceId,
                    claim.Item.RunId, capture, envelope, ct);

                if (saved is Result<CaptureSaveResult>.Failure failure)
                    throw new StoreRefusalException(failure.Error.Message);

                var captureResult = ((Result<CaptureSaveResult>.Success)saved).Value;
                detailLink ??= captureResult.LinkId;
                if (captureResult.IsPostCreated)
                    created++;
                if (captureResult.IsUpdated)
                    captured++;
                else
                    unchanged++;
                savedKeys.Add(capture.ExternalKey);
            }
            if (readings.Count > remaining || result.Captures.Count > readings.Count)
                limit = RunReasonType.ItemLimit;
        }
        if (result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Unrecognized
            && result.CompletionReasonType is RunReasonType.ItemLimit or RunReasonType.PageLimit)
            limit ??= result.CompletionReasonType;
        if (result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone)
            foreach (LinkObservation observation in result.Links)
            {
                if (result.Captures.Count > 0 && !savedKeys.Contains(observation.ExternalKey))
                    continue;
                if (result.OutcomeType == FetchOutcomeType.Gone && (claim.Item.Payload is null || claim.Frozen.Type == WorkType.PostFollowUpCapture))
                    continue;

                Result<PostModel> observed = await posts.ObserveLinkAsync(claim.Item.PostSourceId,
                    observation, claim.Item.RunId, ct);

                if (observed is Result<PostModel>.Failure failure)
                    throw new StoreRefusalException(failure.Error.Message);
            }

        int discovered = 0;
        int savedResults = 0;
        if (claim.Frozen.Type == WorkType.PostFollowUpCapture && limit is null)
            await PostgresDiscoveryRepository.CompleteDetailAsync(connection, transaction, claim.Item, result.OutcomeType, detailLink,
                now, result.RetryAfter is { } detailWait ? now + detailWait : null, ct);

        if (claim.Frozen.Type == WorkType.PostContentProcessing)
        {
            savedResults = await PostgresProcessingRepository.CompleteAsync(connection, transaction, claim.Frozen, claim.Item,
                processingOutput, now, ct, retryProcessing);
            if (processingOutput is not null && savedResults > 0)
                captured++;
        }
        else if (claim.Frozen.Type == WorkType.PostPreviewCapture && limit is null && result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone)
        {
            var (found, isPageLimit) = await PostgresDiscoveryRepository.CompleteCatalogAsync(connection, transaction, claim.Frozen,
                claim.Item, result.Next, now, ct);
            discovered = found;
            if (isPageLimit)
                await connection.ExecuteAsync(transaction,
                    "UPDATE scfd.runs SET completion_reason_type=COALESCE(completion_reason_type,@reason),is_enumeration_complete=false WHERE id=@id",
                    ct, ("id", claim.Item.RunId), ("reason", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.PageLimit)));
        }
        else if (limit is null && result.OutcomeType == FetchOutcomeType.Ok && claim.Frozen.Type != WorkType.PostFollowUpCapture)
        {
            int max = (claim.Frozen.Pipeline.Limits.MaxItems ?? options.Value.MaxItems)
                + (claim.Frozen.Pipeline.Limits.MaxPages ?? 100);
            await using NpgsqlCommand count = connection.Command(transaction,
                "SELECT count(*)::int FROM scfd.work_item WHERE run_id=@run", ("run", claim.Item.RunId));
            int existing = (int)(await count.ExecuteScalarAsync(ct))!;
            bool isPageLimit = false;
            // New targets first, then the rest: the budget never goes to the same few known items.
            foreach (StepTarget target in await RunPlanner.OrderForAdmissionAsync(connection, transaction, claim.Frozen, result.Next,
                now, ct))
            {
                if (existing >= max)
                {
                    await connection.ExecuteAsync(transaction,
                        "UPDATE scfd.runs SET completion_reason_type=@reason,is_enumeration_complete=false WHERE id=@id", ct,
                        ("id", claim.Item.RunId), ("reason", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.ItemLimit)));
                    break;
                }

                RunPlanner.EnqueueResultType queued = await RunPlanner.EnqueueAsync(connection, transaction, claim.Frozen,
                    claim.Item.RunId, target, now, ct);
                isPageLimit |= queued == RunPlanner.EnqueueResultType.PageLimit;
                if (queued == RunPlanner.EnqueueResultType.Enqueued)
                {
                    existing++;
                    discovered++;
                }
            }
            if (isPageLimit)
                await connection.ExecuteAsync(transaction,
                    "UPDATE scfd.runs SET completion_reason_type=coalesce(completion_reason_type,@reason),is_enumeration_complete=false WHERE id=@id",
                    ct, ("id", claim.Item.RunId), ("reason", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.PageLimit)));
        }

        bool ok = result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone;
        bool refused = IsRefusal(result.OutcomeType);
        if (resumableCapture)
            now = clock.GetUtcNow();
        bool rateLimitedCapture = resumableCapture && result.OutcomeType == FetchOutcomeType.RateLimited;
        bool gatedByExistingCooldown = rateLimitedCapture && result.ResourceUsage.Requests == 0 && result.RetryAfter is not null;
        if (refused && !gatedByExistingCooldown)
            await BackoffAsync(connection, transaction, claim, result, now, ct);
        else if (ok && claim.Frozen.Type != WorkType.PostContentProcessing)
            await ClearBackoffAsync(connection, transaction, claim, now, ct);
        DateTimeOffset? resumeAt = rateLimitedCapture && limit is null
            ? await RateLimitedCaptureResumeAtAsync(connection, transaction, claim, result.RetryAfter, gatedByExistingCooldown, now, ct)
            : null;
        bool deferred = resumeAt is not null;
        bool stopForHost = refused && !deferred || result.OutcomeType == FetchOutcomeType.NetworkError;
        if (storeOperation is int index)
        {
            var measurement = claim.Frozen.Type switch
            {
                WorkType.PostPreviewCapture => new StepOperationResult(Input: result.Next.Count, Output: discovered),
                WorkType.PostContentProcessing => new StepOperationResult(Input: 1, Output: savedResults),
                _ => new StepOperationResult(Input: readings.Count, Output: captured + unchanged,
                    Message: result.OutcomeType is FetchOutcomeType.Gone ? "Marked the detail as gone." : null),
            };
            trace.End(index, withinLimits || claim.Frozen.Type == WorkType.PostContentProcessing
                ? measurement : new(StepOperationStatus.Skipped, Message: "The run reached its limit before saving."));
        }
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.work_item SET state=@state,outcome=@outcome,last_error=@message,
              finished_at=CASE WHEN @deferred THEN NULL ELSE @now END,
              not_before=COALESCE(@resume::timestamptz,not_before),lease_owner=NULL,lease_until=NULL WHERE id=@id;
            UPDATE scfd.step_attempts SET finished_at=@now,outcome=@outcome,message=@message,
              retry_at=GREATEST(@retry::timestamptz,(
                SELECT GREATEST(s.paused_until,s.retry_after_until,l.paused_until)
                FROM scfd.host_state s JOIN scfd.host_lane l ON l.host_key=s.host_key
                WHERE s.host_key=@host AND l.lane=@lane AND NOT @ok AND @network)),
              http_status=@http,discovered=@discovered,operations=@operations::jsonb
              WHERE work_item_id=@id AND attempt=@attempt;
            UPDATE scfd.runs SET pages=pages+CASE WHEN @deferred THEN 0 ELSE 1 END,
              captured=captured+@captured,new_posts=new_posts+@created,unchanged=unchanged+@unchanged,
              discovered=discovered+@discovered,failed=failed+@failed,requests=requests+@requests,bytes=bytes+@bytes,
              cost_usd_est=cost_usd_est+@cost,is_enumeration_complete=(is_enumeration_complete OR @complete) AND completion_reason_type IS NULL,
              fetch_outcome_type=CASE WHEN @ok THEN fetch_outcome_type ELSE @outcome END,message=@message WHERE id=@run
            """, ct, ("id", claim.Item.WorkItemId), ("run", claim.Item.RunId), ("now", now),
            ("state", deferred ? "queued" : ok ? "done" : refused ? "blocked" : "failed"),
            ("outcome", SnakeCaseEnum<FetchOutcomeType>.ToText(result.OutcomeType)), ("deferred", deferred), ("resume", resumeAt),
            ("message", result.Message), ("captured", captured), ("created", created), ("unchanged", unchanged), ("discovered", discovered),
            ("retry", result.RetryAfter is { } retry ? now + retry : null), ("http", httpStatus is { } status ? (short)status : null),
            ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("network", claim.Frozen.Type != WorkType.PostContentProcessing),
            ("attempt", claim.Item.Attempt+1), ("operations", trace.Snapshot()),
            ("failed", ok || deferred ? 0 : 1), ("requests", checked((int)Math.Min(result.ResourceUsage.Requests, int.MaxValue))),
            ("bytes", result.ResourceUsage.Bytes), ("cost", result.ResourceUsage.EstimatedUsd), ("complete", result.IsEnumerationComplete && limit is null), ("ok", ok));
        foreach ((string resource, long units) in new[] { ("requests", result.ResourceUsage.Requests), ("bytes", result.ResourceUsage.Bytes) })
        {
            if (units <= 0)
                continue;

            await connection.ExecuteAsync(transaction,
                """
                INSERT INTO scfd.resource_usage(id,at,run_id,work_item_id,pipeline_id,tenant_id,host_key,lane,resource,units,source)
                VALUES (@id,@now,@run,@item,@pipeline,NULL,@host,@lane,@resource,@units,'estimate')
                """, ct, ("id", Guid.CreateVersion7(now)), ("now", now), ("run", claim.Item.RunId),
                ("item", claim.Item.WorkItemId), ("pipeline", claim.Item.PipelineId), ("host", claim.Item.HostKey),
                ("lane", claim.Item.Lane), ("resource", resource), ("units", units));
        }

        await using (NpgsqlCommand pending = connection.Command(transaction,
            "SELECT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))", ("run", claim.Item.RunId)))
        {
            if (await pending.ExecuteScalarAsync(ct) is true)
                limit ??= await LimitAsync(connection, transaction, claim, now, ct, resumableCapture);
        }

        // The verdict comes with the terminal write, so only the transaction that finished the run judges it.
        string? verdict;
        if (stopForHost || limit is not null)
        {
            await connection.ExecuteAsync(transaction,
                """
                UPDATE scfd.work_item SET state='blocked',finished_at=@now,last_error=@message,lease_owner=NULL,lease_until=NULL
                  WHERE run_id=@run AND state IN ('queued','running')
                """, ct, ("run", claim.Item.RunId), ("now", now), ("message", result.Message ?? "Run limit reached."));
            await using NpgsqlCommand finish = connection.Command(transaction,
                $"""
                UPDATE scfd.runs r SET status='partial',finished_at=@now,completion_reason_type=@reason,
                  is_enumeration_complete=false WHERE r.id=@run RETURNING {PipelineAutoOff.Verdict}
                """, ("run", claim.Item.RunId), ("now", now),
                ("reason", SnakeCaseEnum<RunReasonType>.ToText(limit ?? RunReasonType.SourceOutcome)));
            verdict = await finish.ExecuteScalarAsync(ct) as string;
        }
        else if (deferred)
        {
            await connection.ExecuteAsync(transaction,
                """
                UPDATE scfd.runs SET status='paused',message='Capture resumes after the provider cooldown.' WHERE id=@id
                """, ct, ("id", claim.Item.RunId));
            verdict = null;
        }
        else
        {
            await using NpgsqlCommand finish = connection.Command(transaction,
                $"""
                UPDATE scfd.runs r SET status=CASE WHEN completion_reason_type IS NOT NULL THEN 'partial'
                    WHEN failed=0 THEN 'completed' WHEN captured+unchanged>0 THEN 'partial' ELSE 'failed' END,
                  completion_reason_type=coalesce(completion_reason_type,CASE WHEN failed=0 THEN @exhausted ELSE @detailFailures END),finished_at=@now
                WHERE r.id=@run AND NOT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))
                RETURNING {PipelineAutoOff.Verdict}
                """, ("run", claim.Item.RunId), ("now", now), ("exhausted", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.Exhausted)),
                ("detailFailures", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.DetailFailures)));
            verdict = await finish.ExecuteScalarAsync(ct) as string;
        }
        await transaction.CommitAsync(ct);

        return verdict == "failed";
    }

    private async Task<RunReasonType?> LimitAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        DateTimeOffset now,
        CancellationToken ct,
        bool resumableCapture)
    {
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            SELECT captured+unchanged,requests,bytes,
              CASE WHEN @resumable THEN COALESCE((
                SELECT sum(GREATEST(interval '0',LEAST(COALESCE(a.finished_at,@now),
                  CASE WHEN a.outcome='interrupted' THEN a.started_at+@lease ELSE @now END)-a.started_at))
                FROM scfd.step_attempts a WHERE a.run_id=r.id
              ),interval '0') ELSE @now-coalesce(started_at,queued_at) END
            FROM scfd.runs r WHERE id=@id
            """, ("id", claim.Item.RunId), ("now", now), ("resumable", resumableCapture), ("lease", options.Value.LeaseDuration));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        PipelineLimits limits = claim.Frozen.Pipeline.Limits;

        if (claim.Frozen.Type is not (WorkType.PostPreviewCapture or WorkType.PostContentProcessing)
            && reader.GetInt32(0) >= (limits.MaxItems ?? options.Value.MaxItems))
            return RunReasonType.ItemLimit;
        if (reader.GetInt32(1) >= (limits.MaxRequests ?? options.Value.MaxRequests))
            return RunReasonType.RequestLimit;
        if (reader.GetInt64(2) >= (limits.MaxBytes ?? options.Value.MaxBytes))
            return RunReasonType.ByteLimit;
        if (reader.GetFieldValue<TimeSpan>(3) >= (limits.MaxDuration ?? options.Value.MaxDuration))
            return RunReasonType.TimeLimit;

        return null;
    }

    private static async Task<DateTimeOffset?> RateLimitedCaptureResumeAtAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, WorkClaim claim, TimeSpan? delay, bool gated, DateTimeOffset now, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT GREATEST(h.paused_until,h.retry_after_until,l.paused_until,@retry::timestamptz)
            FROM scfd.host_state h JOIN scfd.host_lane l ON l.host_key=h.host_key
            WHERE h.host_key=@host AND l.lane=@lane AND (@gated OR (
              SELECT count(*) FROM scfd.step_attempts
              WHERE work_item_id=@item AND outcome='rate_limited' AND http_status IS NOT NULL) < @limit)
            """, ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("item", claim.Item.WorkItemId),
            ("retry", delay is { } wait ? now + wait : null), ("limit", MaxRateLimitResumesPerItem), ("gated", gated));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct) || reader.IsDBNull(0))
            return null;

        DateTimeOffset until = reader.GetFieldValue<DateTimeOffset>(0);
        return until > now ? until : null;
    }

    private async Task BackoffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        StepResult result,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET consecutive_failures=consecutive_failures+1,last_challenge_type=@challenge,
              paused_until=greatest(coalesce(paused_until,@now),@now+greatest(@retry,
                @backoff*power(2::double precision,least(consecutive_failures,6)))),updated_at=@now
            WHERE host_key=@host AND lane=@lane
            """, ct, ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("now", now),
            ("retry", result.RetryAfter ?? TimeSpan.Zero), ("backoff", options.Value.RefusalBackoff),
            ("challenge", result.ChallengeType?.ToString()));
    }

    /// <summary>Ends a lane's refusal streak once a network step on it succeeds.</summary>
    private static Task<int> ClearBackoffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET consecutive_failures=0,last_challenge_type=NULL,updated_at=@now
            WHERE host_key=@host AND lane=@lane AND (consecutive_failures<>0 OR last_challenge_type IS NOT NULL)
            """, ct, ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("now", now));
    }

    internal static bool IsRefusal(FetchOutcomeType outcome)
    {
        return outcome is FetchOutcomeType.Challenge or FetchOutcomeType.WaitingRoom or FetchOutcomeType.Blocked
            or FetchOutcomeType.RateLimited or FetchOutcomeType.RobotsDisallowed or FetchOutcomeType.Restricted or FetchOutcomeType.LoginRequired;
    }

    /// <summary>Carries the post store's refusal of a capture or an observation, with its message.</summary>
    internal sealed class StoreRefusalException(string message) : Exception(message);
}
