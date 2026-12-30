using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Time;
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
    IEnumerable<IStepBroker> brokers,
    IUtcClock clock,
    ILogger<WorkClaimer> logger)
{
    /// <summary>Holds the maximum number of counted claims per work item.</summary>
    internal const int MaxAttemptsPerItem = 5;

    /// <summary>Holds the maximum number of work items one claim call passes without claiming them.</summary>
    private const int MaxPassedItemsPerCall = 20;

    private readonly string[] _steps = [.. brokers.Select(broker => $"{broker.AdapterKey} {broker.StepKey}")];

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
    private async Task<(WorkClaim? Claim, StepItem? Passed, string? Verdict)> TryClaimAsync(
        ClaimPoolType pool,
        Guid[] loaded,
        CancellationToken ct)
    {
        DateTimeOffset now = clock.UtcNow;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        (Guid[] runs, string[] lanes) = await PostgresWorkItemRepository.ReadOpenAsync(connection, transaction, pool, loaded, now,
            fetching.Value.MaximumStartWait, options.Value.MaxRequests, ct);

        if (runs.Length == 0 || lanes.Length == 0)
            return (null, null, null);

        if (await PostgresWorkItemRepository.LockNextDueAsync(connection, transaction, pool, loaded, runs, lanes, _steps, now,
                fetching.Value.MaximumStartWait, options.Value.MaxRequests, ct) is not { } due)
            return (null, null, null);

        StepItem item = due.Item;
        WorkClaim? claim = null;
        LocalizableText? unrunnable = null;
        // A gated resume, a refused start or a missing broker asked for nothing; an item that failed so is never claimed again.
        int counted = item.Attempt - due.UncountedAttempts;
        Exception? failure;

        if (counted >= MaxAttemptsPerItem)
            unrunnable = RunStepTexts.ClaimedOut.ToText([("count", counted)]);
        else if ((failure = Read(due.Frozen, out FrozenRun? frozen)) is not null
                 || frozen is not { Pipeline: not null, ContentSource: not null })
            unrunnable = Unreadable(RunStepTexts.SettingsUnreadable, RunStepTexts.SettingsUnreadableAt, RunStepTexts.SettingsIncomplete, failure);
        else if ((failure = Read(due.Plan, out ResolvedPlan? plan)) is not null || plan is null)
            unrunnable = Unreadable(RunStepTexts.PlanUnreadable, RunStepTexts.PlanUnreadableAt, RunStepTexts.PlanIncomplete, failure);
        else
            claim = new WorkClaim(item, frozen, plan, RandomNumberGenerator.GetHexString(32, lowercase: true));

        LocalizableText? overtaken = claim is null ? null : await ReadOvertakenAsync(connection, transaction, item, due.Type, ct);

        if (claim is null || overtaken is not null)
        {
            string? verdict = overtaken is null
                ? await FailUnrunnableAsync(connection, transaction, item, unrunnable!, now, ct)
                : await FinishUnreadAsync(connection, transaction, item, overtaken, now, ct);
            await transaction.CommitAsync(ct);
            if (overtaken is null)
            {
                LogWorkItemFailed(item.WorkItemId, item.RunId, unrunnable?.Text);
                await ReleaseTargetAsync(connection, item, due.Type, now, ct);
            }

            return (null, item, verdict);
        }

        // The claim read its limit before it took the locks; a claim that committed in between counts only now.
        if (await PostgresWorkItemRepository.ReadSpentAsync(connection, transaction, pool, item, now,
                options.Value.MaxRequests, ct) is not { } spent)
            return (null, item, null);

        claim = claim with { RequestsLeft = Math.Max(0, (claim.Frozen.Pipeline.Limits.MaxRequests ?? options.Value.MaxRequests) - spent) };
        await PostgresWorkItemRepository.StartAttemptAsync(connection, transaction, claim, now, now + options.Value.LeaseDuration, ct);
        await transaction.CommitAsync(ct);

        return (claim, null, null);
    }

    /// <summary>Reads a stored JSON document, or returns why it does not read.</summary>
    private static Exception? Read<T>(byte[] json, out T? value) where T : class
    {
        try
        {
            value = StoreJson.Deserialize<T>(json, JsonOptionsConstants.Default);
            return null;
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            value = null;
            return error;
        }
    }

    /// <summary>Says which stored document did not read and why, by the exception's type and JSON path only.</summary>
    private static LocalizableText Unreadable(
        ErrorText unreadable,
        ErrorText unreadableAt,
        ErrorText incomplete,
        Exception? error) => error switch
    {
        JsonException { Path: { Length: > 0 } path } => unreadableAt.ToText([("exception", error.GetType().Name), ("path", path)]),
        not null => unreadable.ToText([("exception", error.GetType().Name)]),
        null => incomplete.ToText(),
    };

    /// <summary>Says why a claimed item needs no request any more, or null while its page is still to be read.</summary>
    /// <remarks>Another run may read it while this one waits, as under a paused pipeline, which holds nothing.</remarks>
    private static async Task<LocalizableText?> ReadOvertakenAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        WorkType? type,
        CancellationToken ct)
    {
        if (type == WorkType.Check && PostgresDiscoveryRepository.PayloadId(item, "linkId") is { } link)
            return await PostgresLinkRepository.IsCheckedSinceQueuedAsync(connection, transaction, link, item.WorkItemId, ct)
                ? RunStepTexts.LinkCheckedSince.ToText() : null;

        // A follow-up's listing stays its run's until a read releases it or another run takes it.
        if (type == WorkType.PostFollowUpCapture && PostgresDiscoveryRepository.PayloadId(item, "discoveryId") is { } listing)
            return await PostgresDiscoveryRepository.HasLostReservationAsync(connection, transaction, listing, item.RunId, ct)
                ? RunStepTexts.ListingTakenOver.ToText() : null;

        return null;
    }

    /// <summary>Ends an item that needs no request as done and finishes its run if none is left.</summary>
    private static async Task<string?> FinishUnreadAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        LocalizableText message,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await PostgresWorkItemRepository.EndUnreadAsync(connection, transaction, item, message, now, ct);

        return await PostgresRunRepository.FinishAsync(connection, transaction, item.RunId, now, ct);
    }

    /// <summary>Fails an item that cannot run and finishes its run if none is left; returns the verdict then.</summary>
    private static async Task<string?> FailUnrunnableAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        StepItem item,
        LocalizableText message,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await PostgresWorkItemRepository.FailUnclaimedAsync(connection, transaction, item, message, now, ct);

        return await PostgresRunRepository.FinishAsync(connection, transaction, item.RunId, now, ct);
    }

    /// <summary>Releases a failed item's target as after a failed read, so it is neither picked first next nor lost.</summary>
    /// <remarks>Call it after the failure's commit: a page listing the same ad holds the listing and wants the lane.</remarks>
    private static async Task ReleaseTargetAsync(
        NpgsqlConnection connection,
        StepItem item,
        WorkType? type,
        DateTimeOffset now,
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
    private partial void LogWorkItemFailed(
        Guid workItemId,
        Guid runId,
        string? reason);
}
