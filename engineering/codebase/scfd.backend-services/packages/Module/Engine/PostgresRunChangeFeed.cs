using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Data.Notifications;
using WoD.Sdk.Beta.Be.Data.Notifications.BackgroundServices;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Listens for run changes on one dedicated connection and fans them out to subscribers.</summary>
/// <remarks>Described in <c>packages/Module/Engine/engine.md</c> § Run feed.</remarks>
internal sealed partial class PostgresRunChangeFeed : IRunChangeFeed, IPostgresNotificationHandler, IHostedService, IDisposable
{
    /// <summary>Holds the channel the <c>084</c> trigger notifies.</summary>
    internal const string ChannelName = "scfd_run_changed";

    private readonly ConcurrentDictionary<Subscriber, byte> subscribers = new();
    private readonly TaskCompletionSource listening = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly PostgresNotificationListenerBackgroundService listener;
    private readonly int subscriberCapacity;
    private readonly ILogger logger;

    /// <summary>Creates the feed over the module's database.</summary>
    /// <param name="store">The module's store.</param>
    /// <param name="options">The reconnect wait and the buffer size.</param>
    /// <param name="timeProvider">The clock that paces reconnects.</param>
    /// <param name="loggers">Creates the loggers of the feed and its listener.</param>
    public PostgresRunChangeFeed(
        IOptions<ScfdModuleOptions> store,
        IOptions<ScfdRunChangeFeedOptions> options,
        TimeProvider timeProvider,
        ILoggerFactory loggers)
    {
        subscriberCapacity = options.Value.SubscriberCapacity;
        logger = loggers.CreateLogger<PostgresRunChangeFeed>();
        // The feed runs a listener of its own: the host's shared one is on the host's database, which may be another.
        listener = new(
            new PostgresNotificationOptions { ConnectionString = store.Value.ConnectionString, ReconnectDelay = options.Value.ReconnectDelay },
            [this], timeProvider, loggers.CreateLogger<PostgresNotificationListenerBackgroundService>());
    }

    /// <summary>Gets a task that completes once the listener holds its <c>LISTEN</c>.</summary>
    internal Task Listening => listening.Task;

    /// <summary>Gets the number of subscribers that hold a buffer.</summary>
    internal int SubscriberCount => subscribers.Count;

    /// <inheritdoc />
    string IPostgresNotificationHandler.Channel => ChannelName;

    /// <inheritdoc />
    public IAsyncEnumerable<RunChange> SubscribeAsync(CancellationToken cancellationToken)
    {
        // Registered now, not on the first read, so a write that follows this call is never missed.
        var subscriber = new Subscriber(subscriberCapacity);
        subscribers.TryAdd(subscriber, 0);

        // A caller that never enumerates still gives its buffer back when the token is cancelled; the enumeration disposes this.
        var release = cancellationToken.Register(() => subscribers.TryRemove(subscriber, out _));

        return ReadAsync(subscriber, release, cancellationToken);
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken) => listener.StartAsync(cancellationToken);

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await listener.StopAsync(cancellationToken);
        foreach (var subscriber in subscribers.Keys)
            subscriber.Complete();
    }

    /// <inheritdoc />
    public void Dispose() => listener.Dispose();

    /// <inheritdoc />
    public ValueTask OnSubscribedAsync(CancellationToken cancellationToken)
    {
        // Whatever was written before this LISTEN reached no one, so a subscriber that was already there reads everything again.
        Publish(RunChange.Resync);
        listening.TrySetResult();

        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask HandleAsync(string payload, CancellationToken cancellationToken)
    {
        Publish(payload);

        return ValueTask.CompletedTask;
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

    private async IAsyncEnumerable<RunChange> ReadAsync(
        Subscriber subscriber,
        CancellationTokenRegistration release,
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

    [LoggerMessage(EventId = 1010, Level = LogLevel.Warning,
        Message = "SCFD run change notification ignored ({ExceptionType}); its payload is not a run change")]
    private partial void LogNotificationIgnored(string exceptionType);
}
