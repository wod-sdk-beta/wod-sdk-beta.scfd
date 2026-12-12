using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;

/// <summary>Sends the run feed to every hub client: a run's first change in a window at once, its later ones as one hint when the window closes.</summary>
/// <remarks>
/// Any caller allowed to connect may read every run over REST, so the hint goes to all of them. A run's first change in a
/// window is sent as it arrives; its further changes in that window keep only the latest, which goes out when the window
/// closes and counts as that run's first send of the next window. A resync clears what was gathered and goes out first.
/// </remarks>
internal sealed class RunChangeBroadcaster(
    IRunChangeFeed feed,
    IHubContext<ScfdHub, IScfdHubClient> hub,
    TimeProvider timeProvider,
    ILogger<RunChangeBroadcaster> logger) : BackgroundService
{
    /// <summary>Holds how long a run's later changes gather before the latest status of the run is sent.</summary>
    internal static readonly TimeSpan Window = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan RestartDelay = TimeSpan.FromSeconds(5);

    private readonly Lock gate = new();
    // The runs whose change already went out in the open window; a further change of theirs waits in pending.
    private readonly HashSet<Guid> sent = [];
    private Dictionary<Guid, RunChange> pending = [];
    private bool isResyncSent;
    private bool isResyncPending;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var isRestart = false;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // A restart follows a failure that lost what was gathered, so every console reads again.
                lock (gate)
                    isResyncPending |= isRestart;
                await RunAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogError(error, "SCFD run broadcast failed; restarting");
                isRestart = true;
                await Task.Delay(RestartDelay, timeProvider, stoppingToken);
            }
        }
    }

    private async Task RunAsync(CancellationToken stoppingToken)
    {
        // Ends the gathering with this cycle, so a restart never leaves a second reader behind.
        using var cycle = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        using var timer = new PeriodicTimer(Window, timeProvider);
        var reading = GatherAsync(cycle.Token);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await FlushAsync();
                if (reading.IsCompleted)
                    break;
            }
        }
        catch
        {
            // A stop or a failed flush ends the cycle; the reader is awaited before this returns, so it never outlives the cycle,
            // and a fault of its own is logged rather than lost or thrown over the failure that ended the cycle.
            await cycle.CancelAsync();
            await ObserveAsync(reading);
            throw;
        }

        // The reader ended by itself: its fault restarts the cycle, and a clean end returns.
        await cycle.CancelAsync();
        await reading;
    }

    private async Task ObserveAsync(Task reading)
    {
        try
        {
            await reading;
        }
        catch (OperationCanceledException)
        {
            // The cycle's own cancellation ended the reader.
        }
        catch (Exception error)
        {
            logger.LogError(error, "SCFD run broadcast reader failed while its cycle ended");
        }
    }

    private async Task GatherAsync(CancellationToken cancellationToken)
    {
        await foreach (var change in feed.SubscribeAsync(cancellationToken))
        {
            var (isResync, run) = Accept(change);

            if (isResync)
                await hub.Clients.All.RunsResync();
            if (run is not null)
                await SendAsync(run);
        }
    }

    /// <summary>Takes one change in and returns what goes out at once: a resync, a run's change, or nothing.</summary>
    private (bool IsResync, RunChange? Run) Accept(RunChange change)
    {
        lock (gate)
        {
            if (change.IsResync)
            {
                // The console reads everything again, so what was gathered is moot.
                pending.Clear();
                if (isResyncSent)
                {
                    isResyncPending = true;
                    return default;
                }

                isResyncSent = true;
                isResyncPending = false;
                return (true, null);
            }

            // A change behind a waiting resync waits with it, so the resync goes out first.
            if (!isResyncPending && sent.Add(change.RunId))
                return (false, change);

            pending[change.RunId] = change;
            return default;
        }
    }

    private async Task FlushAsync()
    {
        Dictionary<Guid, RunChange> batch;
        bool isResync;

        lock (gate)
        {
            batch = pending;
            pending = [];
            isResync = isResyncPending;
            isResyncPending = false;

            // What goes out now is the first send of the window that opens, so a run that keeps changing is sent once per window.
            sent.Clear();
            sent.UnionWith(batch.Keys);
            isResyncSent = isResync;
        }

        if (isResync)
            await hub.Clients.All.RunsResync();

        foreach (var change in batch.Values)
            await SendAsync(change);
    }

    private async Task SendAsync(RunChange change) =>
        await hub.Clients.All.RunChanged(new RunChangedMessage(change.RunId, change.PipelineId, change.PostSourceId, change.Status));
}
