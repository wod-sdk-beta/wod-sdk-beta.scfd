using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;

/// <summary>Sends the run feed to every hub client, batching a run's later changes per window.</summary>
/// <remarks>Described in <c>packages/Module/Engine/engine.md</c> § Run feed.</remarks>
internal sealed partial class RunChangeBroadcaster(
    IRunChangeFeed feed,
    IHubContext<ScfdHub, IScfdHubClient> hub,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<RunChangeBroadcaster> logger) : BackgroundService
{
    /// <summary>Holds how long a run's later changes gather before the latest status of the run is sent.</summary>
    internal static readonly TimeSpan Window = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan RestartDelay = TimeSpan.FromSeconds(5);

    private readonly FailureStreak _cycleFailures = new(clock);
    private readonly FailureStreak _readerFailures = new(clock);
    private readonly Lock _gate = new();
    // The runs whose change already went out in the open window; a further change of theirs waits in _pending.
    private readonly HashSet<Guid> _sent = [];
    private Dictionary<Guid, RunChange> _pending = [];
    private bool _isResyncSent;
    private bool _isResyncPending;

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var isRestart = false;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // A restart follows a failure that lost what was gathered, so every console reads again.
                lock (_gate)
                    _isResyncPending |= isRestart;
                await RunAsync(stoppingToken);
                return;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                string exceptionType = ExceptionNames.NameOf(error);
                if (_cycleFailures.ShouldWrite(exceptionType))
                {
                    long delayMs = (long)RestartDelay.TotalMilliseconds;
                    LogBroadcastFailed(exceptionType, _cycleFailures.FailureCount, delayMs);
                }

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
                bool isSent = await FlushAsync();
                if (reading.IsCompleted)
                    break;

                // A send that went out while the reader still gathers is what shows a failure streak is over.
                if (isSent)
                    EndFailureStreaks();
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
            string exceptionType = ExceptionNames.NameOf(error);
            if (_readerFailures.ShouldWrite(exceptionType))
                LogReaderFailed(exceptionType, _readerFailures.FailureCount);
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
        lock (_gate)
        {
            if (change.IsResync)
            {
                // The console reads everything again, so what was gathered is moot.
                _pending.Clear();
                if (_isResyncSent)
                {
                    _isResyncPending = true;
                    return default;
                }

                _isResyncSent = true;
                _isResyncPending = false;
                return (true, null);
            }

            // A change behind a waiting resync waits with it, so the resync goes out first.
            if (!_isResyncPending && _sent.Add(change.RunId))
                return (false, change);

            _pending[change.RunId] = change;
            return default;
        }
    }

    private void EndFailureStreaks()
    {
        _readerFailures.End();
        if (_cycleFailures.End() is { } recovery)
            LogBroadcastRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds);
    }

    /// <summary>Sends what gathered in the closing window; false when nothing had.</summary>
    private async Task<bool> FlushAsync()
    {
        Dictionary<Guid, RunChange> batch;
        bool isResync;

        lock (_gate)
        {
            batch = _pending;
            _pending = [];
            isResync = _isResyncPending;
            _isResyncPending = false;

            // What goes out now is the first send of the window that opens, so a run that keeps changing is sent once per window.
            _sent.Clear();
            _sent.UnionWith(batch.Keys);
            _isResyncSent = isResync;
        }

        if (isResync)
            await hub.Clients.All.RunsResync();

        foreach (var change in batch.Values)
            await SendAsync(change);

        return isResync || batch.Count > 0;
    }

    private async Task SendAsync(RunChange change)
    {
        await hub.Clients.All.RunChanged(new RunChangedMessage(change.RunId, change.PipelineId, change.ContentSourceId, change.Status));
    }

    [LoggerMessage(EventId = 3001, Level = LogLevel.Error,
        Message = "SCFD run broadcast failed ({ExceptionType}), {FailureCount} so far; restarting in {DelayMs}ms")]
    private partial void LogBroadcastFailed(
        string exceptionType,
        int failureCount,
        long delayMs);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Information,
        Message = "SCFD run broadcast recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogBroadcastRecovered(
        int failureCount,
        int suppressedCount,
        long elapsedMs);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Error,
        Message = "SCFD run broadcast reader failed while its cycle ended ({ExceptionType}), {FailureCount} so far")]
    private partial void LogReaderFailed(string exceptionType, int failureCount);
}
