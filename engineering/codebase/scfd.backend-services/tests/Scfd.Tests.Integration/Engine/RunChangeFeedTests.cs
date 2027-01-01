using System.Collections.Concurrent;
using System.Diagnostics;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Checks the run change feed over PostgreSQL: notifications, commit and rollback, and a lost listener.</summary>
public sealed class RunChangeFeedTests
{
    private static readonly TimeSpan Within = TimeSpan.FromSeconds(5);

    private const string InsertRun = "INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status) "
        + "VALUES (@id,@pipeline,'capture','schedule',now(),now(),'queued')";

    // An ended run leaves its pipeline free, so one pipeline takes any number of them.
    private const string InsertEndedRun = "INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,finished_at,status) "
        + "VALUES (@id,@pipeline,'capture','schedule',clock_timestamp(),now(),now(),'completed')";

    [Fact]
    public async Task Feed_ShouldYieldTheRunsIdsAndStatus_WhenARowIsInsertedAndThenUpdated()
    {
        await using var lane = await Lane.StartAsync();
        var runId = Guid.NewGuid();

        await lane.Host.ExecuteAsync(InsertRun, ("id", runId), ("pipeline", lane.PipelineId));
        var queued = await lane.Collector.WaitForAsync(change => change.RunId == runId, Within);
        await lane.Host.ExecuteAsync("UPDATE scfd.runs SET status = 'running', started_at = now() WHERE id = @id", ("id", runId));
        var running = await lane.Collector.WaitForAsync(change => change.RunId == runId && change.Status == RunStatus.Running, Within);

        queued.Should().Be(new RunChange(runId, lane.PipelineId, lane.ContentSourceId, RunStatus.Queued));
        running.Should().Be(new RunChange(runId, lane.PipelineId, lane.ContentSourceId, RunStatus.Running));
    }

    [Fact]
    public async Task Feed_ShouldYieldNothingBeforeCommit_AndTheRunOnceCommitted()
    {
        await using var lane = await Lane.StartAsync();
        var runId = Guid.NewGuid();
        await using var connection = new NpgsqlConnection(lane.Host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();

        await InsertAsync(connection, transaction, runId, lane.PipelineId);
        await Task.Delay(TimeSpan.FromMilliseconds(750));

        lane.Collector.Snapshot().Should().BeEmpty("a notification leaves the database only when its transaction commits");

        await transaction.CommitAsync();

        (await lane.Collector.WaitForAsync(change => change.RunId == runId, Within)).Should().NotBeNull();
    }

    [Fact]
    public async Task Feed_ShouldYieldNothingForARolledBackWrite()
    {
        await using var lane = await Lane.StartAsync();
        var rolledBack = Guid.NewGuid();
        var committed = Guid.NewGuid();
        await using (var connection = new NpgsqlConnection(lane.Host.ConnectionString))
        {
            await connection.OpenAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            await InsertAsync(connection, transaction, rolledBack, lane.PipelineId);
            await transaction.RollbackAsync();
        }

        // The committed write after it proves the feed was live and that the rolled back one never came.
        await lane.Host.ExecuteAsync(InsertRun, ("id", committed), ("pipeline", lane.PipelineId));
        await lane.Collector.WaitForAsync(change => change.RunId == committed, Within);

        lane.Collector.Snapshot().Select(change => change.RunId).Should().Equal(committed);
    }

    [Fact]
    public async Task Feed_ShouldYieldOneResync_AfterTheListenerConnectionDropsAndReconnects()
    {
        await using var lane = await Lane.StartAsync();

        await DropListenerAsync(lane);
        // The listener waits its reconnect delay on the host's fake clock, so the test advances it until the listener returns.
        var resync = await lane.Collector.WaitForAsync(change => change.IsResync, Within,
            () => lane.Host.Clock.Advance(TimeSpan.FromMilliseconds(100)));
        var runId = Guid.NewGuid();
        await lane.Host.ExecuteAsync(InsertRun, ("id", runId), ("pipeline", lane.PipelineId));
        var afterwards = await lane.Collector.WaitForAsync(change => change.RunId == runId, Within);

        resync.Should().Be(RunChange.Resync);
        afterwards.Should().NotBeNull("the listener holds its LISTEN again");
        lane.Collector.Snapshot().Count(change => change.IsResync).Should().Be(1);
    }

    [Fact]
    public async Task Feed_ShouldYieldAResyncFirst_WhenASubscriberWasThereBeforeTheListener()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdRunChangeFeed());
        var feed = host.Services.GetRequiredService<PostgresRunChangeFeed>();
        await using var early = feed.SubscribeAsync(CancellationToken.None).GetAsyncEnumerator();

        await feed.StartAsync(CancellationToken.None);
        var first = await ReadAsync(early);
        await feed.StopAsync(CancellationToken.None);

        first.Should().Be(RunChange.Resync, "a run written between the subscription and the LISTEN was announced to no one");
    }

    [Fact]
    public async Task Feed_ShouldLoseNoRun_WhenRunsAreWrittenWhileTheListenerDropsAndReconnects()
    {
        await using var lane = await Lane.StartAsync();
        using var stop = new CancellationTokenSource();
        var known = new ConcurrentDictionary<Guid, byte>();
        // Reads every run again at a resync, as a console does, and otherwise only the run a change names.
        var reading = ReadRunsAsync(lane, known, stop.Token);
        var written = new List<Guid>();

        for (var drop = 0; drop < 3; drop++)
        {
            await DropListenerAsync(lane);
            // The listener's reconnect wait ends somewhere between these writes, so some fall into the gap and some do not.
            for (var index = 0; index < 20; index++)
            {
                var runId = Guid.NewGuid();
                await lane.Host.ExecuteAsync(InsertEndedRun, ("id", runId), ("pipeline", lane.PipelineId));
                written.Add(runId);
                lane.Host.Clock.Advance(TimeSpan.FromMilliseconds(10));
            }
        }

        var waited = Stopwatch.StartNew();
        while (!written.TrueForAll(known.ContainsKey) && waited.Elapsed < Within)
        {
            lane.Host.Clock.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Delay(25);
        }

        written.Where(runId => !known.ContainsKey(runId)).Should().BeEmpty("a resync follows every gap, and a change every other write");
        await stop.CancelAsync();
        await reading;
    }

    [Fact]
    public async Task Feed_ShouldYieldOneResyncBeforeTheNextChange_WhenASubscribersBufferDropsAChange()
    {
        await using var lane = await Lane.StartAsync(options => options.SubscriberCapacity = 2);
        // Subscribed at the call and not read until the writes are done, so its buffer of two overflows.
        await using var slow = lane.Feed.SubscribeAsync(CancellationToken.None).GetAsyncEnumerator();

        var written = new List<Guid>();
        for (var index = 0; index < 4; index++)
            written.Add(await WriteAsync(lane));
        var afterTheDrop = await WriteAsync(lane);

        var first = await ReadAsync(slow);
        var second = await ReadAsync(slow);
        var third = await ReadAsync(slow);
        var next = await WriteAsync(lane);
        var last = await ReadAsync(slow);

        first.Should().Be(RunChange.Resync, "the buffer dropped the oldest changes, so the reader reads everything again before any change");
        second.RunId.Should().Be(written[^1]);
        third.RunId.Should().Be(afterTheDrop);
        last.RunId.Should().Be(next, "one resync covers the drop, and the next change follows it plainly");
        last.IsResync.Should().BeFalse();
    }

    [Fact]
    public async Task Feed_ShouldReleaseASubscribersBuffer_WhenItsTokenIsCancelledBeforeAnyRead()
    {
        await using var lane = await Lane.StartAsync();
        // The lane's collector holds one subscription of its own, so the count is read against it.
        var baseline = lane.SubscriberCount;
        using var cancel = new CancellationTokenSource();

        var neverRead = lane.Feed.SubscribeAsync(cancel.Token);

        lane.SubscriberCount.Should().Be(baseline + 1, "a subscription holds its buffer from the call, before any read");

        await cancel.CancelAsync();

        lane.SubscriberCount.Should().Be(baseline, "cancelling the token releases the buffer although the sequence was never enumerated");
        GC.KeepAlive(neverRead);
    }

    private static Task DropListenerAsync(Lane lane)
    {
        return lane.Host.ExecuteAsync("SELECT pg_terminate_backend(pid) FROM pg_stat_activity "
            + "WHERE datname = current_database() AND query LIKE 'LISTEN %scfd_run_changed%'");
    }

    private static async Task ReadRunsAsync(
        Lane lane,
        ConcurrentDictionary<Guid, byte> known,
        CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var change in lane.Feed.SubscribeAsync(cancellationToken))
            {
                if (!change.IsResync)
                {
                    known.TryAdd(change.RunId, 0);
                    continue;
                }

                await using var connection = new NpgsqlConnection(lane.Host.ConnectionString);
                await connection.OpenAsync(cancellationToken);
                foreach (var runId in await connection.ReadAllAsync(null, "SELECT id FROM scfd.runs", row => row.GetGuid(0), cancellationToken))
                    known.TryAdd(runId, 0);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static async Task<Guid> WriteAsync(Lane lane)
    {
        // A pipeline holds one active run at a time, so each write queues its run on a pipeline of its own.
        var (_, pipelineId, _) = await lane.Host.RegisterAsync("overflow-" + Guid.NewGuid().ToString("N")[..8] + ".example");
        var runId = Guid.NewGuid();
        await lane.Host.ExecuteAsync(InsertRun, ("id", runId), ("pipeline", pipelineId));
        // The collector reads the same notifications in order, so once it has this one every earlier one is in each buffer.
        (await lane.Collector.WaitForAsync(change => change.RunId == runId, Within)).Should().NotBeNull();
        return runId;
    }

    private static async Task<RunChange> ReadAsync(IAsyncEnumerator<RunChange> reader)
    {
        (await reader.MoveNextAsync().AsTask().WaitAsync(Within)).Should().BeTrue();
        return reader.Current;
    }

    private static async Task InsertAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        Guid pipelineId)
    {
        await using var command = new NpgsqlCommand(InsertRun, connection, transaction);
        command.Parameters.AddWithValue("id", runId);
        command.Parameters.AddWithValue("pipeline", pipelineId);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Holds a migrated store, a pipeline, the feed listening on it and a subscriber collecting its changes.</summary>
    private sealed class Lane : IAsyncDisposable
    {
        private readonly PostgresRunChangeFeed _feed;

        private Lane(
            EngineHost host,
            PostgresRunChangeFeed feed,
            Guid pipelineId,
            Guid contentSourceId,
            Collector collector)
        {
            Host = host;
            _feed = feed;
            PipelineId = pipelineId;
            ContentSourceId = contentSourceId;
            Collector = collector;
        }

        internal EngineHost Host { get; }
        internal Guid PipelineId { get; }
        internal Guid ContentSourceId { get; }
        internal Collector Collector { get; }
        internal IRunChangeFeed Feed => _feed;
        internal int SubscriberCount => _feed.SubscriberCount;

        internal static async Task<Lane> StartAsync(Action<ScfdRunChangeFeedOptions>? configure = null)
        {
            var host = await EngineHost.StartAsync(services => services.AddScfdRunChangeFeed()
                .Configure(options =>
                {
                    options.ReconnectDelay = TimeSpan.FromMilliseconds(100);
                    configure?.Invoke(options);
                }));
            var (_, pipelineId, _) = await host.RegisterAsync();
            using var scope = host.Services.CreateScope();
            var pipeline = EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(pipelineId));
            var feed = host.Services.GetRequiredService<PostgresRunChangeFeed>();
            await feed.StartAsync(CancellationToken.None);
            await feed.Listening.WaitAsync(Within);
            // The registration queued no run, so the collector starts clean.
            return new Lane(host, feed, pipelineId, pipeline.ContentSourceId, new Collector(feed));
        }

        public async ValueTask DisposeAsync()
        {
            await Collector.DisposeAsync();
            await _feed.StopAsync(CancellationToken.None);
            await Host.DisposeAsync();
        }
    }

    /// <summary>Pumps a subscription into a list the test reads, so a wait never abandons a pending read.</summary>
    private sealed class Collector : IAsyncDisposable
    {
        private readonly List<RunChange> _items = [];
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _pump;

        internal Collector(IRunChangeFeed feed)
        {
            // Subscribing registers at once, so the subscription exists before the pump starts.
            var changes = feed.SubscribeAsync(_stop.Token);
            _pump = Task.Run(async () =>
            {
                try
                {
                    await foreach (var change in changes)
                        lock (_items)
                            _items.Add(change);
                }
                catch (OperationCanceledException)
                {
                }
            });
        }

        internal IReadOnlyList<RunChange> Snapshot()
        {
            lock (_items)
                return [.. _items];
        }

        internal async Task<RunChange?> WaitForAsync(
            Func<RunChange, bool> match,
            TimeSpan within,
            Action? onPoll = null)
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < within)
            {
                if (Snapshot().FirstOrDefault(match) is { } found)
                    return found;

                onPoll?.Invoke();
                await Task.Delay(25);
            }

            return null;
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            await _pump;
            _stop.Dispose();
        }
    }
}
