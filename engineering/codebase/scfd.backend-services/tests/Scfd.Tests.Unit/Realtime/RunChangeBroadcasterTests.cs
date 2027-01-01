using System.Runtime.CompilerServices;
using AwesomeAssertions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Unit.Realtime;

public sealed class RunChangeBroadcasterTests
{
    [Fact]
    public async Task Broadcaster_ShouldRestartAndAskClientsToReload_WhenTheFeedFails()
    {
        var change = new RunChange(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), RunStatus.Running);
        var hub = new RecordingHub();
        var feed = new FailingOnceFeed(change, hub.Resynced.Task);
        var clock = new FakeTimeProvider();
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock).AddSingleton<IRunChangeFeed>(feed);
        services.AddScfdRunHub();
        services.AddSingleton<IHubContext<ScfdHub, IScfdHubClient>>(hub);
        await using var provider = services.BuildServiceProvider();
        var broadcaster = provider.GetServices<IHostedService>().Single(service => service.GetType().Name == "RunChangeBroadcaster");

        await broadcaster.StartAsync(CancellationToken.None);
        var waited = System.Diagnostics.Stopwatch.StartNew();

        // The clock moves until the restart delay and a send window have passed.
        while (hub.Sent.Count < 2 && waited.Elapsed < TimeSpan.FromSeconds(10))
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(5);
        }

        await broadcaster.StopAsync(CancellationToken.None);

        feed.Subscriptions.Should().Be(2, "the broadcaster subscribes again after the failure");
        hub.Sent.Should().Equal(["resync", change.RunId.ToString()], "the clients read everything again, then changes flow");
    }

    /// <summary>Fails its first subscription; the next sends one change once the clients were told to reload.</summary>
    private sealed class FailingOnceFeed(RunChange change, Task resynced) : IRunChangeFeed
    {
        private int _subscriptions;

        internal int Subscriptions => _subscriptions;

        public async IAsyncEnumerable<RunChange> SubscribeAsync([EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _subscriptions) == 1)
                throw new InvalidOperationException("The feed broke.");

            await resynced.WaitAsync(cancellationToken);
            yield return change;
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
    }

    /// <summary>A hub that records what every client is sent; the broadcaster addresses no one else.</summary>
    private sealed class RecordingHub : IHubContext<ScfdHub, IScfdHubClient>, IHubClients<IScfdHubClient>, IScfdHubClient
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _sent = new();

        internal TaskCompletionSource Resynced { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal IReadOnlyCollection<string> Sent => _sent;

        IHubClients<IScfdHubClient> IHubContext<ScfdHub, IScfdHubClient>.Clients => this;

        IGroupManager IHubContext<ScfdHub, IScfdHubClient>.Groups => throw new NotSupportedException();

        IScfdHubClient IHubClients<IScfdHubClient>.All => this;

        public Task RunChanged(RunChangedMessage message)
        {
            _sent.Enqueue(message.RunId.ToString());
            return Task.CompletedTask;
        }

        public Task RunsResync()
        {
            _sent.Enqueue("resync");
            Resynced.TrySetResult();
            return Task.CompletedTask;
        }

        IScfdHubClient IHubClients<IScfdHubClient>.AllExcept(IReadOnlyList<string> excludedConnectionIds)
        {
            throw new NotSupportedException();
        }

        IScfdHubClient IHubClients<IScfdHubClient>.Client(string connectionId)
        {
            throw new NotSupportedException();
        }

        IScfdHubClient IHubClients<IScfdHubClient>.Clients(IReadOnlyList<string> connectionIds)
        {
            throw new NotSupportedException();
        }

        IScfdHubClient IHubClients<IScfdHubClient>.Group(string groupName)
        {
            throw new NotSupportedException();
        }

        IScfdHubClient IHubClients<IScfdHubClient>.GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds)
        {
            throw new NotSupportedException();
        }

        IScfdHubClient IHubClients<IScfdHubClient>.Groups(IReadOnlyList<string> groupNames)
        {
            throw new NotSupportedException();
        }

        IScfdHubClient IHubClients<IScfdHubClient>.User(string userId)
        {
            throw new NotSupportedException();
        }

        IScfdHubClient IHubClients<IScfdHubClient>.Users(IReadOnlyList<string> userIds)
        {
            throw new NotSupportedException();
        }
    }
}
