using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Schedules runs and processes recoverable, fenced work claims.</summary>
public sealed class ScfdEngine
{
    /// <summary>Holds the maximum number of counted claims per work item.</summary>
    internal const int MaxAttemptsPerItem = WorkClaimer.MaxAttemptsPerItem;

    private readonly RunScheduler _scheduler;
    private readonly WorkClaimer _claimer;
    private readonly WorkExecutor _executor;
    private readonly HostUnpauser _unpauser;

    internal ScfdEngine(
        RunScheduler scheduler,
        WorkClaimer claimer,
        WorkExecutor executor,
        HostUnpauser unpauser)
    {
        _scheduler = scheduler;
        _claimer = claimer;
        _executor = executor;
        _unpauser = unpauser;
    }

    /// <summary>Coalesces missed schedule ticks into one current execution per pipeline and work kind.</summary>
    public Task<int> QueueDueAsync(CancellationToken cancellationToken = default)
    {
        return _scheduler.QueueDueAsync(cancellationToken);
    }

    /// <summary>Claims one due item, shared pool then parallel pool, and runs it; false when none can work.</summary>
    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken = default)
    {
        WorkClaim? claim = await ClaimAsync(ClaimPoolType.Shared, cancellationToken) ?? await ClaimAsync(ClaimPoolType.Parallel, cancellationToken);

        if (claim is null)
            return false;

        await ExecuteAsync(claim, cancellationToken);

        return true;
    }

    /// <summary>Runs one claim: the step, the extraction, the fenced result write and the auto-off check.</summary>
    internal Task ExecuteAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        return _executor.ExecuteAsync(claim, cancellationToken);
    }

    /// <summary>Claims one due item from a pool, or returns null when no lane of it can work.</summary>
    /// <remarks>Fails an item that cannot run in the claim's own transaction, then claims the next due one.</remarks>
    internal Task<WorkClaim?> ClaimAsync(ClaimPoolType pool, CancellationToken ct)
    {
        return _claimer.ClaimAsync(pool, ct);
    }

    /// <summary>Lifts a host's pause as the operator: the one write that undoes a refusal's lane backoff.</summary>
    /// <remarks>Check <see cref="HostUnpause.WasPaused"/>: an unpaused host still has stale values cleared.</remarks>
    /// <param name="hostKey">The host, as <c>pipelines hosts</c> prints it.</param>
    /// <param name="lane">The one lane to clear, or null for every lane of the host.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>The values before the write, or NotFound for a host with no planned work or a lane it lacks.</returns>
    public Task<Result<HostUnpause>> UnpauseHostAsync(
        string hostKey,
        string? lane = null,
        CancellationToken ct = default)
    {
        return _unpauser.UnpauseHostAsync(hostKey, lane, ct);
    }

    /// <summary>Names the pool a claim draws from.</summary>
    internal enum ClaimPoolType
    {
        /// <summary>The runs that fetch one item at a time: one running item per host lane.</summary>
        Shared,

        /// <summary>The runs that set parallel fetches above one: each may hold that many running items.</summary>
        Parallel,
    }

    internal sealed record WorkClaim(
        StepItem Item,
        FrozenRun Frozen,
        ResolvedPlan Plan,
        string Owner)
    {
        /// <summary>Gets how many requests the run's budget had left when the item was claimed.</summary>
        internal int RequestsLeft { get; init; }
    }
}
