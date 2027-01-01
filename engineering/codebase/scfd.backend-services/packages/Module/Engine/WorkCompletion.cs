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
        CancellationToken ct,
        bool retryProcessing,
        bool resumableCapture)
    {
        // Read before the completion holds a connection or a lock: under the posts lock it must never wait for a second one.
        ContentSourceSettingsEntity? source = readings.Count > 0 ? await posts.ReadSettingsAsync(claim.Item.ContentSourceId, ct) : null;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        // Before any row, so the transaction takes its id under the lock: the delivery log reads events in that id's order.
        if (claim.Frozen.Type != WorkType.PostContentProcessing || result.Links.Count > 0)
            await connection.LockPostsAsync(transaction, ct);
        // Lock the run before its claim, as cancellation does; a cancelled or expired result only counts what it cost.
        bool isHeld = await PostgresRunRepository.LockForResultAsync(connection, transaction, claim.Item.RunId, ct);

        // Read after the locks that can wait long, so a lease that ran out meanwhile is seen.
        DateTimeOffset now = clock.UtcNow;
        isHeld = isHeld && await PostgresWorkItemRepository.LockClaimAsync(connection, transaction, claim.Item.WorkItemId, claim.Owner, now, ct);

        if (!isHeld)
        {
            await PostgresRunRepository.AddLateCostAsync(connection, transaction, claim, result.ResourceUsage, now, ct);
            await transaction.CommitAsync(ct);

            return false;
        }

        (RunReasonType? limit, int used) = await LimitAsync(connection, transaction, claim, now, ct);
        // A full run takes nothing more; a result fetched as the run met another limit is stored before the run stops.
        bool isFull = limit == RunReasonType.ItemLimit;
        bool ok = IsRead(result.OutcomeType);
        bool refused = IsRefusal(result.OutcomeType);
        result = await SettleDeferralAsync(connection, transaction, claim, result, now, ct);
        // An item whose host, model or broker was never asked for it is not yet read rather than failed.
        bool isNotYet = result is
        {
            OutcomeType: FetchOutcomeType.FetchTimeout or FetchOutcomeType.CapabilityUnavailable, IsDeferred: true, RetryAfter: not null,
        };
        SavedReadings saved = result.OutcomeType == FetchOutcomeType.Ok
            ? await SaveReadingsAsync(connection, transaction, claim, result, source, readings, used, trace, ct) : SavedReadings.None;
        int captured = saved.Captured;
        if (saved.IsCutShort)
            limit ??= RunReasonType.ItemLimit;
        if (result.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Unrecognized
            && result.CompletionReasonType is RunReasonType.ItemLimit or RunReasonType.PageLimit)
            limit ??= result.CompletionReasonType;
        if (ok)
            await ObserveLinksAsync(connection, transaction, claim, result, saved.Keys, ct);

        // A link that could not be read moves on in the queue, so the links behind it are reached.
        if (!ok && !isNotYet && claim.Frozen.Type is WorkType.Check or WorkType.Refresh
            && PostgresDiscoveryRepository.ReadPayloadId(claim.Item, "linkId") is { } unread)
            await PostgresLinkRepository.RecordFailedCheckAsync(connection, transaction, unread, now, ct);

        int discovered = 0;
        int savedResults = 0;
        if (claim.Frozen.Type == WorkType.PostFollowUpCapture && !isFull && !isNotYet)
        {
            await PostgresDiscoveryRepository.CompleteDetailAsync(connection, transaction, claim.Item, result.OutcomeType, saved.DetailLink,
                now, result.RetryAfter is { } detailWait ? now + detailWait : null, ct);
            // After the capture's own time, so the pipeline whose run captured the listing stays its first.
            await sightings.RecordDetailAsync(connection, transaction, claim.Item, clock.UtcNow, ct);
        }

        // The cursor keeps a page the host refused or the network lost; any other answer finishes the page.
        bool isPageFinished = claim.Frozen.Type == WorkType.PostPreviewCapture && !isNotYet
            && limit is not (RunReasonType.ItemLimit or RunReasonType.PageLimit)
            && !IsHostRefusal(result.OutcomeType) && result.OutcomeType is not (FetchOutcomeType.NetworkError or FetchOutcomeType.FetchTimeout);
        PostgresDiscoveryRepository.StoredListings listings = isPageFinished
            ? await PostgresDiscoveryRepository.StoreListingsAsync(connection, transaction, claim.Frozen, claim.Item, result.Next, now, ct)
            : new([], false);
        if (result.OutcomeType == FetchOutcomeType.Ok)
            await sightings.RecordListedAsync(connection, transaction, claim.Frozen, claim.Item, result.Next, now, ct);

        // A reading not yet asked about stays its run's, as it was queued.
        if (claim.Frozen.Type == WorkType.PostContentProcessing && !isNotYet)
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
                await PostgresRunRepository.SetCompletionReasonIfNoneAsync(connection, transaction, claim.Item.RunId, RunReasonType.PageLimit, ct);
        }
        else if (limit is null && result.OutcomeType == FetchOutcomeType.Ok && claim.Frozen.Type != WorkType.PostFollowUpCapture)
        {
            discovered = await AdmitTargetsAsync(connection, transaction, claim, result.Next, now, ct);
        }

        if (resumableCapture)
            now = clock.UtcNow;
        (DateTimeOffset? resumeAt, bool pausesHost) = await SettleHostAsync(connection, transaction, claim, result, httpStatus, isNotYet,
            resumableCapture, limit, now, ct);
        bool deferred = resumeAt is not null;
        bool stopForHost = refused && pausesHost && !deferred || result.OutcomeType == FetchOutcomeType.NetworkError;
        if (storeOperation is int index)
        {
            var measurement = claim.Frozen.Type switch
            {
                WorkType.PostPreviewCapture => new StepOperationResult(Input: result.Next.Count, Output: discovered, Message: trace.Refused),
                WorkType.PostContentProcessing => new StepOperationResult(Input: 1, Output: savedResults),
                _ => new StepOperationResult(Input: readings.Count, Output: captured + saved.Unchanged,
                    Message: result.OutcomeType is FetchOutcomeType.Gone ? RunStepTexts.MarkedGone.ToText() : trace.Refused),
            };
            trace.End(index, isFull ? new(StepOperationStatus.Skipped, Message: RunStepTexts.LimitBeforeSaving.ToText()) : measurement);
        }
        // The item and the run say why a capture was left out, each reason once.
        string? message = saved.Refusals.Select(RefusalMessage).Distinct().Aggregate(result.Message, (said, refusal) =>
            said is null ? refusal : RunStepTexts.Pair.ToText([("first", said), ("second", refusal)]));
        await PostgresWorkItemRepository.RecordResultAsync(connection, transaction, claim, result, new(
            State: deferred ? "queued" : ok ? "done" : refused ? "blocked" : "failed", IsDeferred: deferred, ResumeAt: resumeAt, IsOk: ok,
            IsNotYet: isNotYet, Message: message, Captured: captured, Created: saved.Created, Unchanged: saved.Unchanged, Discovered: discovered,
            Failed: (ok || deferred ? 0 : 1) + saved.Refusals.Count, HttpStatus: httpStatus, Operations: trace.Snapshot(),
            CategoryPath: IsDetail(claim) ? PublishedCategoryPath(result.Captures) : null), now, ct);
        foreach ((string resource, long units) in new[] { ("requests", result.ResourceUsage.Requests), ("bytes", result.ResourceUsage.Bytes) })
        {
            if (units <= 0)
                continue;

            await PostgresRunRepository.AddResourceUsageAsync(connection, transaction, claim, resource, units, now, ct);
        }

        string? verdict = await EndRunAsync(connection, transaction, claim, result, limit, stopForHost, isPaused: deferred && !isNotYet, now, ct);
        await transaction.CommitAsync(ct);

        return verdict == "failed";
    }

    /// <summary>Ends the deferral of a result that waiting longer would not help; any other result stays as it is.</summary>
    private async Task<StepResult> SettleDeferralAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        StepResult result,
        DateTimeOffset now,
        CancellationToken ct)
    {
        // A page that takes all of a second run's requests is out of any run's reach: it fails, or it would stop every run.
        int maxRequests = claim.Frozen.Pipeline.Limits.MaxRequests ?? options.Value.MaxRequests;
        if (result is { OutcomeType: FetchOutcomeType.FetchTimeout, IsDeferred: true } && claim.RequestsLeft == maxRequests
            && result.ResourceUsage.Requests >= maxRequests
            && await PostgresWorkItemRepository.WasLeftByLastRunAsync(connection, transaction, claim.Item, ct))
            result = result with { IsDeferred = false, RetryAfter = null };
        // It waits the run's duration limit from its first claim that found no broker; the run itself may be older.
        if (result is { OutcomeType: FetchOutcomeType.CapabilityUnavailable, IsDeferred: true }
            && !await PostgresWorkItemRepository.IsBrokerAwaitedAsync(connection, transaction, claim.Item.WorkItemId,
                claim.Frozen.Pipeline.Limits.MaxDuration ?? options.Value.MaxDuration, now, ct))
            result = result with { IsDeferred = false, RetryAfter = null };

        return result;
    }

    /// <summary>Saves the captures the run still has room for; a page whose every capture is refused throws.</summary>
    private async Task<SavedReadings> SaveReadingsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        StepResult result,
        ContentSourceSettingsEntity? source,
        IReadOnlyList<(Capture Capture, PostEnvelope Envelope)> readings,
        int used,
        StepTrace trace,
        CancellationToken ct)
    {
        int captured = 0;
        int created = 0;
        int unchanged = 0;
        Guid? detailLink = null;
        var savedKeys = new HashSet<string>(StringComparer.Ordinal);
        var refusals = new List<Exception>();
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
        bool isCutShort = captured + unchanged + refusals.Count < readings.Count || result.Captures.Count > readings.Count;
        // A page whose every capture is refused fails its item, as any refused result does.
        if (refusals.Count > 0 && captured + unchanged == 0)
            throw refusals[0];

        return new(captured, created, unchanged, detailLink, savedKeys, refusals, isCutShort);
    }

    /// <summary>Records what a result says of its links, but for those whose capture was not saved.</summary>
    private async Task ObserveLinksAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        StepResult result,
        HashSet<string> savedKeys,
        CancellationToken ct)
    {
        foreach (LinkObservation observation in result.Links)
        {
            if (result.Captures.Count > 0 && !savedKeys.Contains(observation.ExternalKey))
                continue;
            // A page found gone is evidence on the link the store holds for it, and on nothing when it holds none.
            string? key = result.OutcomeType == FetchOutcomeType.Gone
                ? await PostgresLinkRepository.ReadStoredKeyAsync(connection, transaction, claim.Item.ContentSourceId, observation.ExternalKey,
                    PostgresDiscoveryRepository.ReadPayloadId(claim.Item, "discoveryId"), ct) : observation.ExternalKey;
            if (key is null)
                continue;

            Result<Guid> observed = await posts.ObserveLinkAsync(connection, transaction, claim.Item.ContentSourceId,
                observation with { ExternalKey = key }, claim.Item.RunId, ct);

            if (observed is Result<Guid>.Failure failure)
                throw new StoreRefusalException(failure.Error);
        }
    }

    /// <summary>Queues what a result found next, up to the run's budget, and says when a limit left some out.</summary>
    /// <returns>How many targets were queued.</returns>
    private async Task<int> AdmitTargetsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        IReadOnlyList<StepTarget> targets,
        DateTimeOffset now,
        CancellationToken ct)
    {
        int discovered = 0;
        int max = (claim.Frozen.Pipeline.Limits.MaxItems ?? options.Value.MaxItems)
            + (claim.Frozen.Pipeline.Limits.MaxPages ?? 100);
        int existing = await PostgresWorkItemRepository.CountByRunAsync(connection, transaction, claim.Item.RunId, ct);
        bool isPageLimit = false;
        // New targets first, then the rest: the budget never goes to the same few known items.
        foreach (StepTarget target in await RunPlanner.OrderForAdmissionAsync(connection, transaction, claim.Frozen, targets,
            now, ct))
        {
            if (existing >= max)
            {
                await PostgresRunRepository.SetCompletionReasonAsync(connection, transaction, claim.Item.RunId, RunReasonType.ItemLimit, ct);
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
            await PostgresRunRepository.SetCompletionReasonIfNoneAsync(connection, transaction, claim.Item.RunId, RunReasonType.PageLimit, ct);

        return discovered;
    }

    /// <summary>Pauses the claim's lane on its host, or clears what earlier failures left there.</summary>
    /// <returns>When the item is asked again, null when it is not, and whether the result pauses the host.</returns>
    private async Task<(DateTimeOffset? ResumeAt, bool PausesHost)> SettleHostAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        StepResult result,
        int? httpStatus,
        bool isNotYet,
        bool resumableCapture,
        RunReasonType? limit,
        DateTimeOffset now,
        CancellationToken ct)
    {
        bool rateLimitedCapture = resumableCapture && result.OutcomeType == FetchOutcomeType.RateLimited;
        bool gatedByExistingCooldown = rateLimitedCapture && result.ResourceUsage.Requests == 0 && result.RetryAfter is not null;
        // An error pauses the lane as long as the fetch paused the host for it, which it names; a refusal always does.
        bool pausesHost = !isNotYet && (IsRefusal(result.OutcomeType) || result.RetryAfter is not null)
            && HostPauseRules.ShouldPauseHost(result.OutcomeType, httpStatus, result.RetryAfter);
        if (pausesHost && !gatedByExistingCooldown)
            await BackoffAsync(connection, transaction, claim, result, now, ct);
        else if (IsRead(result.OutcomeType) && claim.Frozen.Type != WorkType.PostContentProcessing)
            await PostgresHostRepository.ClearBackoffAsync(connection, transaction, claim.Item.HostKey, claim.Item.Lane,
                result.OutcomeType == FetchOutcomeType.Ok && IsDetail(claim), now, ct);
        DateTimeOffset? resumeAt = isNotYet ? now + result.RetryAfter : rateLimitedCapture && limit is null
            ? await RateLimitedCaptureResumeAtAsync(connection, transaction, claim, result.RetryAfter, gatedByExistingCooldown, now, ct)
            : null;

        return (resumeAt, pausesHost);
    }

    /// <summary>Ends the run's open work at a limit or its host's refusal, then pauses or finishes the run.</summary>
    /// <returns>The run's verdict, or null when this call did not finish it.</returns>
    private async Task<string?> EndRunAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        StepResult result,
        RunReasonType? limit,
        bool stopForHost,
        bool isPaused,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (await PostgresWorkItemRepository.HasOpenAsync(connection, transaction, claim.Item.RunId, ct))
            limit ??= (await LimitAsync(connection, transaction, claim, now, ct)).Limit;

        bool isEnded = stopForHost || limit is not null;
        if (isEnded)
            await PostgresRunRepository.EndOpenWorkAsync(connection, transaction, claim.Item.RunId,
                StoredText.Clean(result.Message) ?? RunStepTexts.LimitReached.Text, limit ?? RunReasonType.SourceOutcome, now, ct);

        // The verdict comes with the terminal write, so only the transaction that finished the run judges it.
        string? verdict = null;
        if (isPaused && !isEnded)
            await PostgresRunRepository.PauseForCooldownAsync(connection, transaction, claim.Item.RunId, ct);
        else
            verdict = await PostgresRunRepository.FinishAsync(connection, transaction, claim.Item.RunId, now, ct);

        return verdict;
    }

    /// <summary>Saves one capture under a savepoint, so a capture the store refuses rolls back alone.</summary>
    /// <returns>What was saved, or why the store refused it.</returns>
    private async Task<(CaptureSaveResult? Saved, Exception? Refusal)> SaveCaptureAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        ContentSourceSettingsEntity? source,
        Capture capture,
        PostEnvelope envelope,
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
            refusal = ModulePostBroker.KeyProblem(error, capture) is { } problem ? new StoreRefusalException(problem) : error;
        }

        await transaction.RollbackAsync(CaptureSavepoint, ct);

        return (null, refusal);
    }

    /// <summary>Says why the store refused a result, without any text of the post.</summary>
    internal static string RefusalMessage(Exception refusal)
    {
        return refusal is StoreRefusalException { Error: var error }
            ? error.Message : RunStepTexts.DataRejected.ToText([("exception", ExceptionNames.NameOf(refusal))]);
    }

    /// <summary>Reads the limit the run has reached, null while it may work on, and how many captures it saved.</summary>
    /// <remarks>Time counts while a claim works, at most a lease each, never while the host is waited for.</remarks>
    private async Task<(RunReasonType? Limit, int Saved)> LimitAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        DateTimeOffset now,
        CancellationToken ct)
    {
        (int saved, int requests, long bytes, TimeSpan worked) = await PostgresRunRepository.ReadSpendAsync(connection, transaction,
            claim.Item.RunId, now, options.Value.LeaseDuration, ct);
        PipelineLimits limits = claim.Frozen.Pipeline.Limits;

        if (claim.Frozen.Type is not (WorkType.PostPreviewCapture or WorkType.PostContentProcessing)
            && saved >= (limits.MaxItems ?? options.Value.MaxItems))
            return (RunReasonType.ItemLimit, saved);
        if (requests >= (limits.MaxRequests ?? options.Value.MaxRequests))
            return (RunReasonType.RequestLimit, saved);
        if (bytes >= (limits.MaxBytes ?? options.Value.MaxBytes))
            return (RunReasonType.ByteLimit, saved);
        if (worked >= (limits.MaxDuration ?? options.Value.MaxDuration))
            return (RunReasonType.TimeLimit, saved);

        return (null, saved);
    }

    private static async Task<DateTimeOffset?> RateLimitedCaptureResumeAtAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        TimeSpan? delay,
        bool gated,
        DateTimeOffset now,
        CancellationToken ct)
    {
        DateTimeOffset? until = await PostgresHostRepository.ReadResumeAtAsync(connection, transaction, claim.Item.HostKey, claim.Item.Lane,
            claim.Item.WorkItemId, delay is { } wait ? now + wait : null, MaxRateLimitResumesPerItem, gated, ct);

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
        int before = await PostgresHostRepository.LockLaneFailuresAsync(connection, transaction, claim.Item.HostKey, claim.Item.Lane, ct);
        // A read that only met the host's running pause asked for nothing: it waits that pause out and is no new failure.
        bool isReplay = result.ResourceUsage.Requests == 0 && result.RetryAfter is not null;
        TimeSpan first = options.Value.RefusalBackoff;
        TimeSpan pause = result.RetryAfter is { } named && (isReplay || !IsRefusal(result.OutcomeType)) ? named
            : HostPauseRules.PauseFor(before, first, first * 64, result.RetryAfter);
        await PostgresHostRepository.PauseLaneAsync(connection, transaction, claim.Item.HostKey, claim.Item.Lane,
            isReplay ? Math.Max(before, 1) : before + 1, isReplay, result.ChallengeType, pause, now, ct);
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
    private static bool IsDetail(WorkClaim claim)
    {
        return claim.Frozen.Adapter.Steps.FirstOrDefault(step => step.Key == claim.Item.StepKey)?.RoleType == StepRoleType.Detail;
    }

    /// <summary>Tells whether the page was read, or found gone.</summary>
    private static bool IsRead(FetchOutcomeType outcome)
    {
        return outcome is FetchOutcomeType.Ok or FetchOutcomeType.Gone;
    }

    internal static bool IsRefusal(FetchOutcomeType outcome)
    {
        return IsHostRefusal(outcome)
            || outcome is FetchOutcomeType.RobotsDisallowed or FetchOutcomeType.Restricted or FetchOutcomeType.LoginRequired;
    }

    /// <summary>Tells whether the host refused the request itself, which says nothing about the page.</summary>
    internal static bool IsHostRefusal(FetchOutcomeType outcome)
    {
        return outcome is FetchOutcomeType.Challenge or FetchOutcomeType.WaitingRoom or FetchOutcomeType.Blocked or FetchOutcomeType.RateLimited;
    }

    /// <summary>Represents what saving a result's readings left in the store.</summary>
    /// <param name="Captured">How many captures updated their link.</param>
    /// <param name="Created">How many posts are new.</param>
    /// <param name="Unchanged">How many captures held nothing new.</param>
    /// <param name="DetailLink">The link of the first capture saved.</param>
    /// <param name="Keys">The external keys of the captures saved.</param>
    /// <param name="Refusals">Why each refused capture was refused.</param>
    /// <param name="IsCutShort">Whether the item limit left captures out.</param>
    private sealed record SavedReadings(
        int Captured,
        int Created,
        int Unchanged,
        Guid? DetailLink,
        HashSet<string> Keys,
        IReadOnlyList<Exception> Refusals,
        bool IsCutShort)
    {
        /// <summary>Holds what a result without a page to save leaves.</summary>
        internal static readonly SavedReadings None = new(0, 0, 0, null, [], [], false);
    }

    /// <summary>Carries the post store's refusal of a capture or an observation, with its message.</summary>
    internal sealed class StoreRefusalException(AppError error) : Exception(error.Message)
    {
        /// <summary>Gets the store's error.</summary>
        internal AppError Error => error;
    }
}
