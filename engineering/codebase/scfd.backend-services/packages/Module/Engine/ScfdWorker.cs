using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Runs explicitly enabled schedules and claims until the host stops.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/packages/Module/Engine/engine.md</c>.</remarks>
internal sealed class ScfdWorker(
    IServiceScopeFactory scopes,
    IOptions<ScfdEngineOptions> options,
    TimeProvider clock,
    ILogger<ScfdWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;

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
                    }
                    catch (Exception error) when (error is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                    {
                        logger.LogError("SCFD scheduler tick failed ({Error}); queued work still runs\n{StackTrace}", EngineExceptions.NameOf(error),
                            EngineExceptions.TraceOf(error));
                    }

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
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error)
                {
                    logger.LogError("SCFD claim tick failed ({Error}); expired work remains recoverable\n{StackTrace}", EngineExceptions.NameOf(error),
                        EngineExceptions.TraceOf(error));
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
    private async Task WaitAsync(Task? shared, List<Task> parallel, CancellationToken stoppingToken)
    {
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        Task poll = Task.Delay(options.Value.PollInterval, clock, cancel.Token);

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
    private Task RunAsync(ScfdEngine.WorkClaim claim, CancellationToken stoppingToken) => Task.Run(async () =>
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
            logger.LogError("SCFD queue tick failed ({Error}); expired work remains recoverable\n{StackTrace}", EngineExceptions.NameOf(error),
                EngineExceptions.TraceOf(error));
        }
    }, CancellationToken.None);
}
