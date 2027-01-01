using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Runs explicitly enabled schedules and claims until the host stops.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/packages/Module/Engine/engine.md</c>.</remarks>
internal sealed partial class ScfdWorker(
    IServiceScopeFactory scopes,
    IOptions<ScfdEngineOptions> options,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<ScfdWorker> logger) : BackgroundService
{
    private readonly FailureStreak _schedulerFailures = new(clock);
    private readonly FailureStreak _claimFailures = new(clock);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            logger.WorkerSwitchedOff(nameof(ScfdWorker), WorkerLogExtensions.EngineSettingKey);
            return;
        }

        Task? shared = null;
        var parallel = new List<Task>();

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                bool claimed = false;

                try
                {
                    await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                    ScfdEngine engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

                    // A scheduler tick that fails rolls back only its own queueing; the claims below still run.
                    try
                    {
                        await engine.QueueDueAsync(stoppingToken);
                        if (_schedulerFailures.End() is { } recovery)
                            LogSchedulerTickRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds);
                    }
                    catch (Exception error) when (error is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        string exceptionType = ExceptionNames.NameOf(error);
                        if (_schedulerFailures.ShouldWrite(exceptionType))
                        {
                            string stackTrace = EngineExceptions.TraceOf(error);
                            LogSchedulerTickFailed(exceptionType, _schedulerFailures.FailureCount, stackTrace);
                        }
                    }

                    // A pass whose slots are all busy asks the store for nothing, so it ends no streak.
                    bool isClaiming = shared is null or { IsCompleted: true }
                        || parallel.Count(task => !task.IsCompleted) < options.Value.ParallelSlots;

                    if (shared is null or { IsCompleted: true }
                        && await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, stoppingToken) is { } sharedClaim)
                    {
                        shared = RunAsync(sharedClaim, stoppingToken);
                        claimed = true;
                    }
                    parallel.RemoveAll(task => task.IsCompleted);
                    while (parallel.Count < options.Value.ParallelSlots
                        && await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, stoppingToken) is { } parallelClaim)
                    {
                        parallel.Add(RunAsync(parallelClaim, stoppingToken));
                        claimed = true;
                    }
                    if (isClaiming && _claimFailures.End() is { } claimRecovery)
                        LogClaimTickRecovered(claimRecovery.FailureCount, claimRecovery.SuppressedCount,
                            (long)claimRecovery.Elapsed.TotalMilliseconds);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error)
                {
                    string exceptionType = ExceptionNames.NameOf(error);
                    if (_claimFailures.ShouldWrite(exceptionType))
                    {
                        string stackTrace = EngineExceptions.TraceOf(error);
                        LogClaimTickFailed(exceptionType, _claimFailures.FailureCount, stackTrace);
                    }
                }

                // A finished claim is dropped here: WhenAny would return at once and spin the worker.
                if (shared is { IsCompleted: true })
                    shared = null;
                parallel.RemoveAll(task => task.IsCompleted);
                if (!claimed)
                    await WaitAsync(shared, parallel, stoppingToken);
            }
        }
        finally
        {
            // A stopped host waits for its claims to see the cancellation; the lease recovers a claim cut short.
            await Task.WhenAll([.. parallel, .. shared is null ? [] : new[] { shared }]);
        }
    }

    /// <summary>Waits for the poll interval or for a running claim to end, whichever comes first.</summary>
    private async Task WaitAsync(
        Task? shared,
        List<Task> parallel,
        CancellationToken stoppingToken)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        Task poll = Task.Delay(options.Value.PollInterval, timeProvider, cancel.Token);

        try
        {
            var running = new List<Task>(parallel.Count + 2) { poll };
            running.AddRange(parallel.Where(task => !task.IsCompleted));
            if (shared is { IsCompleted: false })
                running.Add(shared);
            await Task.WhenAny(running);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The host is stopping; the loop ends at its next check.
        }
        finally
        {
            await cancel.CancelAsync();

            try { await poll; } catch (OperationCanceledException) { /* The poll was only a timer for this wait. */ }
        }
    }

    /// <summary>Runs one claim as a task in its own scope; a failure is logged and the lease recovers it.</summary>
    private Task RunAsync(ScfdEngine.WorkClaim claim, CancellationToken stoppingToken)
    {
        return Task.Run(async () =>
        {
            try
            {
                await using AsyncServiceScope scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ExecuteAsync(claim, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // The host is stopping.
            }
            catch (Exception error)
            {
                string stackTrace = EngineExceptions.TraceOf(error);
                LogClaimRunFailed(ExceptionNames.NameOf(error), stackTrace);
            }
        }, CancellationToken.None);
    }

    [LoggerMessage(EventId = 1003, Level = LogLevel.Error,
        Message = "SCFD scheduler tick failed ({ExceptionType}), {FailureCount} so far; queued work still runs\n{StackTrace}")]
    private partial void LogSchedulerTickFailed(
        string exceptionType,
        int failureCount,
        string stackTrace);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Information,
        Message = "SCFD scheduler tick recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogSchedulerTickRecovered(
        int failureCount,
        int suppressedCount,
        long elapsedMs);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Error,
        Message = "SCFD claim tick failed ({ExceptionType}), {FailureCount} so far; expired work remains recoverable\n{StackTrace}")]
    private partial void LogClaimTickFailed(
        string exceptionType,
        int failureCount,
        string stackTrace);

    [LoggerMessage(EventId = 1006, Level = LogLevel.Information,
        Message = "SCFD claim tick recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogClaimTickRecovered(
        int failureCount,
        int suppressedCount,
        long elapsedMs);

    [LoggerMessage(EventId = 1007, Level = LogLevel.Error,
        Message = "SCFD queue tick failed ({ExceptionType}); expired work remains recoverable\n{StackTrace}")]
    private partial void LogClaimRunFailed(string exceptionType, string stackTrace);
}
