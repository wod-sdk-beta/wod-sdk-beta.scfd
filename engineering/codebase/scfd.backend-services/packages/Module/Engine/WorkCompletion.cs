using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Writes a claim's result in one transaction under the run and item fences and finishes the run.</summary>
internal sealed class WorkCompletion(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    ModulePostBroker posts,
    IOptions<ScfdEngineOptions> options,
    LinkSightingWriter sightings,
    IUtcClock clock)
{
    private const int MaxRateLimitResumesPerItem = 3;
    private const string CaptureSavepoint = "scfd_capture";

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
        // Read before the completion holds a connection or a lock: under the posts lock it must never wait for a second one.
        ContentSourceSettingsEntity? source = readings.Count > 0 ? await posts.ReadSettingsAsync(claim.Item.ContentSourceId, ct) : null;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        // Before any row, so the transaction takes its id under the lock: the delivery log reads events in that id's order.
        if (claim.Frozen.Type != WorkType.PostContentProcessing || result.Links.Count > 0)
            await connection.LockPostsAsync(transaction, ct);
        // Lock the run before its claim, as cancellation does; a cancelled or expired result writes nothing.
        await using (NpgsqlCommand fence = connection.Command(transaction,
            """
            SELECT r.id FROM scfd.runs r WHERE r.id=@run AND r.status IN ('queued','running')
              AND NOT r.is_cancellation_requested FOR NO KEY UPDATE
            """, ("run", claim.Item.RunId)))
        {
            if (await fence.ExecuteScalarAsync(ct) is not Guid)
                return false;
        }

        // Read after the locks that can wait long, so a lease that ran out meanwhile is seen.
        DateTimeOffset now = clock.UtcNow;
        await using (NpgsqlCommand fence = connection.Command(transaction,
            """
            SELECT id FROM scfd.work_item WHERE id=@id AND state='running' AND lease_owner=@owner
              AND lease_until>@now FOR NO KEY UPDATE
            """, ("id", claim.Item.WorkItemId), ("owner", claim.Owner), ("now", now)))
        {
            if (await fence.ExecuteScalarAsync(ct) is not Guid)
                return false;
        }

        RunReasonType? limit = await LimitAsync(connection, transaction, claim, now, ct);
        // A full run takes nothing more; a result fetched as the run met another limit is stored before the run stops.
        bool isFull = limit == RunReasonType.ItemLimit;
        bool ok = result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone;
        bool refused = IsRefusal(result.OutcomeType);
        // A page its host was never asked for is not yet read rather than failed.
        bool isNotYet = claim.Frozen.Type != WorkType.PostContentProcessing
            && result is { OutcomeType: FetchOutcomeType.FetchTimeout, IsDeferred: true, RetryAfter: not null };
        int captured = 0;
        int created = 0;
        int unchanged = 0;
        Guid? detailLink = null;
        var savedKeys = new HashSet<string>(StringComparer.Ordinal);
        var refusals = new List<Exception>();
        if (result.OutcomeType == FetchOutcomeType.Ok)
        {
            await using NpgsqlCommand count = connection.Command(transaction,
                "SELECT captured+unchanged FROM scfd.runs WHERE id=@run", ("run", claim.Item.RunId));
            int used = (int)(await count.ExecuteScalarAsync(ct))!;
            int remaining = claim.Frozen.Type == WorkType.PostPreviewCapture ? readings.Count
                : Math.Max(0, (claim.Frozen.Pipeline.Limits.MaxItems ?? options.Value.MaxItems) - used);
            foreach ((Capture capture, PostEnvelope envelope) in readings)
            {
                if (captured + unchanged == remaining)
                    break;

                (CaptureSaveResult? saved, Exception? refusal) =
                    await SaveCaptureAsync(connection, transaction, claim.Item, source, capture, envelope, ct);
                if (saved is null)
                {
                    refusals.Add(refusal!);
                    trace.Refuse(capture, refusal!);
                    continue;
                }

                detailLink ??= saved.LinkId;
                if (saved.IsPostCreated)
                    created++;
                if (saved.IsUpdated)
                    captured++;
                else
                    unchanged++;
                savedKeys.Add(capture.ExternalKey);
            }
            // A capture neither saved nor refused was left out by the item limit.
            if (captured + unchanged + refusals.Count < readings.Count || result.Captures.Count > readings.Count)
                limit ??= RunReasonType.ItemLimit;
            // A page whose every capture is refused fails its item, as any refused result does.
            if (refusals.Count > 0 && captured + unchanged == 0)
                throw refusals[0];
        }
        if (result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Unrecognized
            && result.CompletionReasonType is RunReasonType.ItemLimit or RunReasonType.PageLimit)
            limit ??= result.CompletionReasonType;
        if (ok)
            foreach (LinkObservation observation in result.Links)
            {
                if (result.Captures.Count > 0 && !savedKeys.Contains(observation.ExternalKey))
                    continue;
                // A page found gone is evidence on the link the store holds for it, and on nothing when it holds none.
                string? key = result.OutcomeType == FetchOutcomeType.Gone
                    ? await StoredKeyAsync(connection, transaction, claim.Item, observation.ExternalKey, ct) : observation.ExternalKey;
                if (key is null)
                    continue;

                Result<PostModel> observed = await posts.ObserveLinkAsync(connection, transaction, claim.Item.ContentSourceId,
                    observation with { ExternalKey = key }, claim.Item.RunId, ct);

                if (observed is Result<PostModel>.Failure failure)
                    throw new StoreRefusalException(failure.Error);
            }

        // A link that could not be read moves on in the queue, so the links behind it are reached.
        if (!ok && !isNotYet && claim.Frozen.Type is WorkType.Check or WorkType.Refresh
            && PostgresDiscoveryRepository.PayloadId(claim.Item, "linkId") is { } unread)
            await PostgresLinkRepository.RecordFailedCheckAsync(connection, transaction, unread, now, ct);

        int discovered = 0;
        int savedResults = 0;
        if (claim.Frozen.Type == WorkType.PostFollowUpCapture && !isFull && !isNotYet)
        {
            await PostgresDiscoveryRepository.CompleteDetailAsync(connection, transaction, claim.Item, result.OutcomeType, detailLink,
                now, result.RetryAfter is { } detailWait ? now + detailWait : null, ct);
            // After the capture's own time, so the pipeline whose run captured the listing stays its first.
            await sightings.RecordDetailAsync(connection, transaction, claim.Item, clock.UtcNow, ct);
        }

        // The cursor keeps a page the host refused or the network lost; any other answer finishes the page.
        bool isPageFinished = claim.Frozen.Type == WorkType.PostPreviewCapture
            && limit is not (RunReasonType.ItemLimit or RunReasonType.PageLimit)
            && !IsHostRefusal(result.OutcomeType) && result.OutcomeType is not (FetchOutcomeType.NetworkError or FetchOutcomeType.FetchTimeout);
        PostgresDiscoveryRepository.StoredListings listings = isPageFinished
            ? await PostgresDiscoveryRepository.StoreListingsAsync(connection, transaction, claim.Frozen, claim.Item, result.Next, now, ct)
            : new([], false);
        if (result.OutcomeType == FetchOutcomeType.Ok)
            await sightings.RecordListedAsync(connection, transaction, claim.Frozen, claim.Item, result.Next, now, ct);

        if (claim.Frozen.Type == WorkType.PostContentProcessing)
        {
            savedResults = await PostgresProcessingRepository.CompleteAsync(connection, transaction, claim.Frozen, claim.Item,
                processingOutput, now, ct, retryProcessing);
            if (processingOutput is not null && savedResults > 0)
                captured++;
        }
        else if (isPageFinished)
        {
            discovered = listings.Ids.Count;
            if (await PostgresDiscoveryRepository.CompleteCatalogAsync(connection, transaction, claim.Frozen, claim.Item, result.Next, listings, now, ct))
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

        if (resumableCapture)
            now = clock.UtcNow;
        bool rateLimitedCapture = resumableCapture && result.OutcomeType == FetchOutcomeType.RateLimited;
        bool gatedByExistingCooldown = rateLimitedCapture && result.ResourceUsage.Requests == 0 && result.RetryAfter is not null;
        // An error pauses the lane as long as the fetch paused the host for it, which it names; a refusal always does.
        bool pausesHost = !isNotYet && (refused || result.RetryAfter is not null)
            && HostPauseRules.ShouldPauseHost(result.OutcomeType, httpStatus, result.RetryAfter);
        if (pausesHost && !gatedByExistingCooldown)
            await BackoffAsync(connection, transaction, claim, result, now, ct);
        else if (ok && claim.Frozen.Type != WorkType.PostContentProcessing)
            await ClearBackoffAsync(connection, transaction, claim, result.OutcomeType == FetchOutcomeType.Ok && IsDetail(claim), now, ct);
        DateTimeOffset? resumeAt = isNotYet ? now + result.RetryAfter : rateLimitedCapture && limit is null
            ? await RateLimitedCaptureResumeAtAsync(connection, transaction, claim, result.RetryAfter, gatedByExistingCooldown, now, ct)
            : null;
        bool deferred = resumeAt is not null;
        bool stopForHost = refused && pausesHost && !deferred || result.OutcomeType == FetchOutcomeType.NetworkError;
        if (storeOperation is int index)
        {
            var measurement = claim.Frozen.Type switch
            {
                WorkType.PostPreviewCapture => new StepOperationResult(Input: result.Next.Count, Output: discovered, Message: trace.Refused),
                WorkType.PostContentProcessing => new StepOperationResult(Input: 1, Output: savedResults),
                _ => new StepOperationResult(Input: readings.Count, Output: captured + unchanged,
                    Message: result.OutcomeType is FetchOutcomeType.Gone ? "Marked the detail as gone." : trace.Refused),
            };
            trace.End(index, isFull ? new(StepOperationStatus.Skipped, Message: "The run reached its limit before saving.") : measurement);
        }
        // The item and the run say why a capture was left out, each reason once.
        string? message = refusals.Count == 0 ? result.Message
            : string.Join(' ', new[] { result.Message }.Concat(refusals.Select(RefusalMessage).Distinct()).OfType<string>());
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
              http_status=@http,discovered=@discovered,operations=@operations::jsonb,observed_category_path=@observed
              WHERE work_item_id=@id AND attempt=@attempt;
            UPDATE scfd.runs SET pages=pages+CASE WHEN @deferred THEN 0 ELSE 1 END,
              captured=captured+@captured,new_posts=new_posts+@created,unchanged=unchanged+@unchanged,
              discovered=discovered+@discovered,failed=failed+@failed,requests=requests+@requests,bytes=bytes+@bytes,
              cost_usd_est=cost_usd_est+@cost,is_enumeration_complete=(is_enumeration_complete OR @complete) AND completion_reason_type IS NULL,
              fetch_outcome_type=CASE WHEN @ok OR @notyet THEN fetch_outcome_type ELSE @outcome END,
              message=CASE WHEN @notyet THEN message ELSE @message END WHERE id=@run
            """, ct, ("id", claim.Item.WorkItemId), ("run", claim.Item.RunId), ("now", now),
            ("state", deferred ? "queued" : ok ? "done" : refused ? "blocked" : "failed"),
            ("outcome", SnakeCaseEnum<FetchOutcomeType>.ToText(result.OutcomeType)), ("deferred", deferred), ("resume", resumeAt),
            ("message", StoredText.Clean(message)), ("captured", captured), ("created", created), ("unchanged", unchanged), ("discovered", discovered),
            ("retry", result.RetryAfter is { } retry ? now + retry : null), ("http", httpStatus is { } status ? (short)status : null),
            ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("network", claim.Frozen.Type != WorkType.PostContentProcessing),
            ("attempt", claim.Item.Attempt+1), ("operations", trace.Snapshot()),
            ("failed", (ok || deferred ? 0 : 1) + refusals.Count), ("requests", checked((int)Math.Min(result.ResourceUsage.Requests, int.MaxValue))),
            ("bytes", result.ResourceUsage.Bytes), ("cost", result.ResourceUsage.EstimatedUsd), ("complete", result.IsEnumerationComplete && limit is null), ("ok", ok),
            ("notyet", isNotYet), ("observed", IsDetail(claim) ? StoredText.Clean(PublishedCategoryPath(result.Captures)) : null));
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
                limit ??= await LimitAsync(connection, transaction, claim, now, ct);
        }

        bool isEnded = stopForHost || limit is not null;
        if (isEnded)
            await connection.ExecuteAsync(transaction,
                """
                UPDATE scfd.work_item SET state='blocked',finished_at=@now,last_error=@message,lease_owner=NULL,lease_until=NULL
                  WHERE run_id=@run AND state IN ('queued','running');
                UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message='Run ended.'
                  WHERE run_id=@run AND finished_at IS NULL;
                UPDATE scfd.runs SET completion_reason_type=@reason,is_enumeration_complete=false WHERE id=@run
                """, ct, ("run", claim.Item.RunId), ("now", now), ("message", StoredText.Clean(result.Message) ?? "Run limit reached."),
                ("reason", SnakeCaseEnum<RunReasonType>.ToText(limit ?? RunReasonType.SourceOutcome)));

        // The verdict comes with the terminal write, so only the transaction that finished the run judges it.
        string? verdict = null;
        if (deferred && !isNotYet && !isEnded)
            await connection.ExecuteAsync(transaction,
                """
                UPDATE scfd.runs SET status='paused',message='Capture resumes after the provider cooldown.' WHERE id=@id
                """, ct, ("id", claim.Item.RunId));
        else
            verdict = await PostgresRunRepository.FinishAsync(connection, transaction, claim.Item.RunId, now, ct);
        await transaction.CommitAsync(ct);

        return verdict == "failed";
    }

    /// <summary>Saves one capture under a savepoint, so a capture the store refuses rolls back alone.</summary>
    /// <returns>What was saved, or why the store refused it.</returns>
    private async Task<(CaptureSaveResult? Saved, Exception? Refusal)> SaveCaptureAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, StepItem item, ContentSourceSettingsEntity? source, Capture capture, PostEnvelope envelope,
        CancellationToken ct)
    {
        await transaction.SaveAsync(CaptureSavepoint, ct);
        Exception refusal;
        try
        {
            Result<CaptureSaveResult> saved = await posts.SaveCaptureAsync(connection, transaction, source, item.ContentSourceId,
                item.RunId, capture, envelope, ct);
            if (saved is Result<CaptureSaveResult>.Success success)
            {
                await transaction.ReleaseAsync(CaptureSavepoint, ct);

                return (success.Value, null);
            }

            refusal = new StoreRefusalException(((Result<CaptureSaveResult>.Failure)saved).Error);
        }
        catch (PostgresException error) when (EngineExceptions.IsRejectedData(error))
        {
            refusal = error;
        }

        await transaction.RollbackAsync(CaptureSavepoint, ct);

        return (null, refusal);
    }

    /// <summary>Says why the store refused a result, without any text of the post.</summary>
    internal static string RefusalMessage(Exception refusal) =>
        refusal is StoreRefusalException ? refusal.Message : $"The store rejected the data ({ExceptionNames.NameOf(refusal)}).";

    /// <summary>Reads the external key of the link the store holds for an item, or null when it holds none.</summary>
    /// <remarks>A catalog may name an item by another key than its page does; the listing then knows its link.</remarks>
    private static async Task<string?> StoredKeyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, StepItem item, string key,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, """
            SELECT external_key FROM scfd.post_links
            WHERE content_source_id=@source
              AND (external_key=@key OR id=(SELECT link_id FROM scfd.discoveries WHERE id=@discovery::uuid))
            ORDER BY external_key=@key LIMIT 1
            """, ct, ("source", item.ContentSourceId), ("key", StoredText.Clean(key)),
            ("discovery", PostgresDiscoveryRepository.PayloadId(item, "discoveryId"))) as string;

    /// <summary>Returns the limit the run has reached, or null while it may work on.</summary>
    /// <remarks>Time counts while a claim works, at most a lease each, never while the host is waited for.</remarks>
    private async Task<RunReasonType?> LimitAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            SELECT captured+unchanged,requests,bytes,COALESCE((
                SELECT sum(upper(span)-lower(span)) FROM (
                  SELECT unnest(range_agg(tstzrange(a.started_at,
                    GREATEST(a.started_at,LEAST(COALESCE(a.finished_at,@now),a.started_at+@lease))))) AS span
                  FROM scfd.step_attempts a WHERE a.run_id=r.id) worked),interval '0')
            FROM scfd.runs r WHERE id=@id
            """, ("id", claim.Item.RunId), ("now", now), ("lease", options.Value.LeaseDuration));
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
        int before = await connection.ScalarAsync(transaction,
            "SELECT consecutive_failures FROM scfd.host_lane WHERE host_key=@host AND lane=@lane FOR NO KEY UPDATE", ct,
            ("host", claim.Item.HostKey), ("lane", claim.Item.Lane)) is int failures ? failures : 0;
        // A read that only met the host's running pause asked for nothing: it waits that pause out and is no new failure.
        bool isReplay = result.ResourceUsage.Requests == 0 && result.RetryAfter is not null;
        TimeSpan first = options.Value.RefusalBackoff;
        TimeSpan pause = result.RetryAfter is { } named && (isReplay || !IsRefusal(result.OutcomeType)) ? named
            : HostPauseRules.PauseFor(before, first, first * 64, result.RetryAfter);
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET consecutive_failures=@failures,
              last_challenge_type=CASE WHEN @replay THEN COALESCE(@challenge,last_challenge_type) ELSE @challenge END,
              paused_until=greatest(coalesce(paused_until,@now),@now+@pause),updated_at=@now
            WHERE host_key=@host AND lane=@lane
            """, ct, ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("now", now), ("pause", pause),
            ("failures", isReplay ? Math.Max(before, 1) : before + 1), ("replay", isReplay), ("challenge", result.ChallengeType?.ToString()));
    }

    /// <summary>Reads what an item's page calls its own category, where its reader publishes it.</summary>
    /// <remarks>The reader convention is <c>sourceFields.fields.categoryPath</c> in a structured node.</remarks>
    private static string? PublishedCategoryPath(IReadOnlyList<Capture> captures)
    {
        foreach (JsonElement node in captures.SelectMany(capture => capture.Structured))
            if (node.ValueKind == JsonValueKind.Object && node.TryGetProperty("sourceFields", out JsonElement source)
                && source.ValueKind == JsonValueKind.Object && source.TryGetProperty("fields", out JsonElement fields)
                && fields.ValueKind == JsonValueKind.Object && fields.TryGetProperty("categoryPath", out JsonElement path)
                && path.ValueKind == JsonValueKind.String)
                return path.GetString();

        return null;
    }

    /// <summary>Tells whether the claim read one item's own page, not a results page or a check.</summary>
    private static bool IsDetail(WorkClaim claim) =>
        claim.Frozen.Adapter.Steps.FirstOrDefault(step => step.Key == claim.Item.StepKey)?.RoleType == StepRoleType.Detail;

    /// <summary>Ends a lane's refusal streak once a network step on it succeeds; a read detail marks recovery.</summary>
    private static Task<int> ClearBackoffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        bool hasReadDetail,
        DateTimeOffset now,
        CancellationToken ct)
    {
        // A refusal or a lifted pause moves updated_at past recovered_at, so only the first detail read after one writes.
        return connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET consecutive_failures=0,last_challenge_type=NULL,
              recovered_at=CASE WHEN @detail THEN @now ELSE recovered_at END,updated_at=@now
            WHERE host_key=@host AND lane=@lane AND (consecutive_failures<>0 OR last_challenge_type IS NOT NULL
              OR @detail AND recovered_at IS DISTINCT FROM updated_at)
            """, ct, ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("now", now), ("detail", hasReadDetail));
    }

    internal static bool IsRefusal(FetchOutcomeType outcome)
    {
        return IsHostRefusal(outcome)
            || outcome is FetchOutcomeType.RobotsDisallowed or FetchOutcomeType.Restricted or FetchOutcomeType.LoginRequired;
    }

    /// <summary>Tells whether the host refused the request itself, which says nothing about the page.</summary>
    internal static bool IsHostRefusal(FetchOutcomeType outcome) =>
        outcome is FetchOutcomeType.Challenge or FetchOutcomeType.WaitingRoom or FetchOutcomeType.Blocked or FetchOutcomeType.RateLimited;

    /// <summary>Carries the post store's refusal of a capture or an observation, with its message.</summary>
    internal sealed class StoreRefusalException(AppError error) : Exception(error.Message)
    {
        /// <summary>Gets the kind of the store's error.</summary>
        internal AppErrorType ErrorType => error.Type;
    }
}
