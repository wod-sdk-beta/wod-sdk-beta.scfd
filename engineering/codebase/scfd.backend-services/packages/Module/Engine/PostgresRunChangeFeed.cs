using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Listens for run changes on one dedicated connection and fans them out to subscribers.</summary>
/// <remarks>Described in <c>packages/Module/Engine/engine.md</c> § Run feed.</remarks>
internal sealed partial class PostgresRunChangeFeed(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IOptions<ScfdRunChangeFeedOptions> options,
    TimeProvider timeProvider,
    ILogger<PostgresRunChangeFeed> logger) : BackgroundService, IRunChangeFeed
{
    /// <summary>Holds the channel the <c>084</c> trigger notifies.</summary>
    internal const string ChannelName = "scfd_run_changed";

    private readonly FailureStreak _listenerFailures = new(new UtcClock(timeProvider));
    private readonly ConcurrentDictionary<Subscriber, byte> subscribers = new();
    private readonly TaskCompletionSource listening = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets a task that completes once the listener holds its <c>LISTEN</c>.</summary>
    internal Task Listening => listening.Task;

    /// <summary>Gets the number of subscribers that hold a buffer.</summary>
    internal int SubscriberCount => subscribers.Count;

    /// <inheritdoc />
    public IAsyncEnumerable<RunChange> SubscribeAsync(CancellationToken cancellationToken)
    {
        // Registered now, not on the first read, so a write that follows this call is never missed.
        var subscriber = new Subscriber(options.Value.SubscriberCapacity);
        subscribers.TryAdd(subscriber, 0);

        // A caller that never enumerates still gives its buffer back when the token is cancelled; the enumeration disposes this.
        var release = cancellationToken.Register(() => subscribers.TryRemove(subscriber, out _));

        return ReadAsync(subscriber, release, cancellationToken);
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        foreach (var subscriber in subscribers.Keys)
            subscriber.Complete();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var isLost = false;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await dataSource.OpenConnectionAsync(stoppingToken);
                connection.Notification += (_, notification) => Publish(notification.Payload);
                await using (var listen = new NpgsqlCommand("LISTEN " + ChannelName, connection))
                    await listen.ExecuteNonQueryAsync(stoppingToken);

                // The first connect has lost nothing; a later one follows a gap whose notifications are gone.
                if (isLost)
                    Publish(RunChange.Resync);
                listening.TrySetResult();
                if (_listenerFailures.End() is { } recovery)
                    LogListenerRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds);
                await WaitAsync(connection, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                string exceptionType = ExceptionNames.NameOf(error);
                if (_listenerFailures.ShouldWrite(exceptionType))
                {
                    long delayMs = (long)options.Value.ReconnectDelay.TotalMilliseconds;
                    LogListenerFailed(exceptionType, _listenerFailures.FailureCount, delayMs);
                }
            }

            isLost = true;
            try
            {
                await Task.Delay(options.Value.ReconnectDelay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private async Task WaitAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        while (true)
        {
            // A quiet interval checks the connection, since a dropped network raises nothing on its own. The wait is
            // Npgsql's own read timeout on the socket, so it is the one wait here that no TimeProvider can drive.
            if (await connection.WaitAsync(options.Value.PingInterval, cancellationToken))
                continue;

            await using var ping = new NpgsqlCommand("SELECT 1", connection);
            await ping.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private void Publish(string payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            Publish(new RunChange(root.GetProperty("runId").GetGuid(), root.GetProperty("pipelineId").GetGuid(),
                root.GetProperty("contentSourceId").GetGuid(), SnakeCaseEnum<RunStatus>.Parse(root.GetProperty("status").GetString()!)));
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            LogNotificationIgnored(ExceptionNames.NameOf(error));
        }
    }

    private void Publish(RunChange change)
    {
        foreach (var subscriber in subscribers.Keys)
            subscriber.Write(change);
    }

    private async IAsyncEnumerable<RunChange> ReadAsync(Subscriber subscriber, CancellationTokenRegistration release,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var change in subscriber.ReadAllAsync(cancellationToken))
            {
                // A dropped change is lost for good, so the subscriber reads everything again before its next change.
                if (subscriber.TakeOverflow() && !change.IsResync)
                    yield return RunChange.Resync;

                yield return change;
            }
        }
        finally
        {
            subscribers.TryRemove(subscriber, out _);
            await release.DisposeAsync();
        }
    }

    /// <summary>Holds one subscriber's bounded buffer and whether it dropped a change.</summary>
    private sealed class Subscriber
    {
        // The writer holds this across its write and the drop callback, so a reader that takes a change also sees its drop.
        private readonly Lock gate = new();
        private readonly Channel<RunChange> channel;
        private bool isOverflowed;

        internal Subscriber(int capacity) =>
            channel = Channel.CreateBounded<RunChange>(new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
            }, _ =>
            {
                lock (gate)
                    isOverflowed = true;
            });

        internal void Write(RunChange change)
        {
            lock (gate)
                channel.Writer.TryWrite(change);
        }

        internal void Complete() => channel.Writer.TryComplete();

        internal IAsyncEnumerable<RunChange> ReadAllAsync(CancellationToken cancellationToken) =>
            channel.Reader.ReadAllAsync(cancellationToken);

        /// <summary>Returns whether a change was dropped since the last call, and clears that.</summary>
        internal bool TakeOverflow()
        {
            lock (gate)
            {
                var wasOverflowed = isOverflowed;
                isOverflowed = false;
                return wasOverflowed;
            }
        }
    }

    [LoggerMessage(EventId = 1008, Level = LogLevel.Warning,
        Message = "SCFD run change listener lost its connection ({ExceptionType}), {FailureCount} so far; reconnecting in {DelayMs}ms")]
    private partial void LogListenerFailed(string exceptionType, int failureCount, long delayMs);

    [LoggerMessage(EventId = 1009, Level = LogLevel.Information,
        Message = "SCFD run change listener reconnected after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogListenerRecovered(int failureCount, int suppressedCount, long elapsedMs);

    [LoggerMessage(EventId = 1010, Level = LogLevel.Warning,
        Message = "SCFD run change notification ignored ({ExceptionType}); its payload is not a run change")]
    private partial void LogNotificationIgnored(string exceptionType);
}
