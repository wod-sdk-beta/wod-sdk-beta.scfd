using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using Scfd.Collection.Tests.Unit.Fetching;

namespace Scfd.Tests.Integration.Capabilities;

public sealed class PostgresFetchHostRepositoryConformanceTests : FetchHostRepositoryConformance, IAsyncLifetime
{
    private ModuleHost _host = null!;
    private PostgresFetchHostRepository _repository = null!;

    protected override IFetchHostRepository Repository => _repository;

    public async Task InitializeAsync()
    {
        _host = await ModuleHost.StartAsync();
        var source = _host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        _repository = new PostgresFetchHostRepository(source, new UtcClock(_host.Clock));
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
    }
}

public sealed class PostgresFetchHostRepositoryTests
{
    [Theory]
    [InlineData("turnstile")]
    [InlineData("geo-block")]
    [InlineData("legal-restriction")]
    public async Task FetchAsync_ShouldRepeatTheKindOfThePause_WhileTheHostRowHoldsIt(string blocker)
    {
        await using var host = await ModuleHost.StartAsync();
        var sample = BlockerCase.Read(Path.Combine(AppContext.BaseDirectory, "Blockers", blocker));
        var page = new Uri("https://paused.example/item/1");
        var origin = new BlockerOrigin().Raise(page, sample);
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        services.AddSingleton<IFetchHostRepository>(new PostgresFetchHostRepository(
            host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), new UtcClock(host.Clock)));
        services.AddSingleton<IFetchTransportFactory>(origin);
        services.AddScfdFetching();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        var fetcher = provider.GetRequiredService<IPageFetcher>();
        var request = new FetchRequest { Uri = page, RobotsPolicyType = RobotsPolicyType.Ignore };

        await fetcher.FetchAsync(request);
        var again = await fetcher.FetchAsync(request);

        (again.OutcomeType, again.ChallengeType).Should().Be((sample.OutcomeType, sample.ChallengeType));
        origin.Requests.Should().ContainSingle("the paused host is asked for nothing");
    }

    [Fact]
    public async Task AcquireAsync_ShouldKeepHostStateAnd304Content_AcrossLeaseOwners()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var firstRepository = new PostgresFetchHostRepository(source, new UtcClock(host.Clock));
        var due = host.Clock.GetUtcNow().AddMinutes(30);
        await using (var first = await firstRepository.AcquireAsync("example.com", CancellationToken.None))
        {
            first.State.NextAllowedAt = due;
            first.State.PausedUntil = due;
            first.State.PauseReason = "Challenge";
            first.State.Robots["https://example.com"] = new(200, "User-agent: *\nDisallow: /private", host.Clock.GetUtcNow(), null, 0);
            first.State.Robots["http://example.com"] = new(301, null, host.Clock.GetUtcNow(), new Uri("http://example.com/robots"), 1);
            await first.SaveAsync(CancellationToken.None);
            await first.SaveValidatorsAsync("https://example.com/event", new("\"v1\"", host.Clock.GetUtcNow(), Encoding.UTF8.GetBytes("event"), "text/html; charset=utf-8"), CancellationToken.None);
        }

        await using var second = await new PostgresFetchHostRepository(source, new UtcClock(host.Clock)).AcquireAsync("example.com", CancellationToken.None);

        second.State.NextAllowedAt.Should().Be(due);
        second.State.PausedUntil.Should().Be(due);
        second.State.Robots["https://example.com"].Should().Be(new RobotsAnswer(200, "User-agent: *\nDisallow: /private", host.Clock.GetUtcNow(), null, 0));
        second.State.Robots["http://example.com"].RedirectsTo.Should().Be(new Uri("http://example.com/robots"), "each origin keeps its own answer");

        var validators = await second.GetValidatorsAsync("https://example.com/event", CancellationToken.None);

        validators!.ETag.Should().Be("\"v1\"");
        Encoding.UTF8.GetString(validators.Body!).Should().Be("event");
    }

    [Fact]
    public async Task AcquireAsync_ShouldReleaseTheAdvisoryLock_WhenAWaitIsCancelled()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var repository = new PostgresFetchHostRepository(source, new UtcClock(host.Clock));
        await using (var first = await repository.AcquireAsync("example.com", CancellationToken.None))
        {
            using var cancellation = new CancellationTokenSource();
            var waiting = repository.AcquireAsync("example.com", cancellation.Token);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var next = await repository.AcquireAsync("example.com", timeout.Token);

        next.State.NextAllowedAt.Should().Be(host.Clock.GetUtcNow(), "the first lease created the host row at the clock's time");
    }

    [Fact]
    public async Task AcquireAsync_ShouldWaitPastACommandsTimeout_WhileAnotherLeaseHoldsTheHost()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        await using var impatient = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(host.ConnectionString) { CommandTimeout = 1 });
        var holder = await new PostgresFetchHostRepository(source, new UtcClock(host.Clock)).AcquireAsync("example.com", CancellationToken.None);
        var waiting = new PostgresFetchHostRepository(impatient, new UtcClock(host.Clock)).AcquireAsync("example.com", CancellationToken.None);

        var ended = await Task.WhenAny(waiting, Task.Delay(TimeSpan.FromSeconds(2.5)));
        await holder.DisposeAsync();

        ended.Should().NotBe(waiting, "only the caller's token ends the wait for a host's lock");
        await using var next = await waiting.WaitAsync(TimeSpan.FromSeconds(20));
        next.State.PausedUntil.Should().BeNull();
    }

    [Fact]
    public async Task AcquireAsync_ShouldUnlockTheHost_WhenCancelledAtTheHostRow()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var repository = new PostgresFetchHostRepository(source, new UtcClock(host.Clock));
        // A session outside the pool: it first holds the host table, then asks for the host's lock.
        await using var outside = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(host.ConnectionString) { Pooling = false }.ConnectionString);
        await outside.OpenAsync();
        await using (var table = await outside.BeginTransactionAsync())
        {
            await ScalarAsync(outside, "LOCK TABLE scfd.host_state IN ACCESS EXCLUSIVE MODE");
            using var cancellation = new CancellationTokenSource();
            var acquiring = repository.AcquireAsync("example.com", cancellation.Token);
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            // The host lock is granted by now: the acquire waits for the table.
            while (!(bool)(await ScalarAsync(outside,
                "SELECT EXISTS (SELECT 1 FROM pg_locks WHERE relation = 'scfd.host_state'::regclass AND NOT granted)"))!)
                await Task.Delay(20, deadline.Token);
            await cancellation.CancelAsync();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => acquiring);
            await table.RollbackAsync();
        }

        var free = await ScalarAsync(outside, "SELECT count(*) = 0 FROM pg_locks WHERE locktype = 'advisory' AND classid = 239017 AND database = (SELECT oid FROM pg_database WHERE datname = current_database())");

        free.Should().Be(true, "an idle pooled connection must not keep the host locked");
    }

    [Fact]
    public async Task SaveAsync_ShouldStoreRobotsWithoutItsNulCharacters()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var repository = new PostgresFetchHostRepository(source, new UtcClock(host.Clock));
        await using (var first = await repository.AcquireAsync("example.com", CancellationToken.None))
        {
            first.State.Robots["https://example.com"] = new(200, "User-agent: *\nDisallow: /private\0", host.Clock.GetUtcNow(), null, 0);
            await first.SaveAsync(CancellationToken.None);
        }

        await using var second = await repository.AcquireAsync("example.com", CancellationToken.None);

        second.State.Robots["https://example.com"].Body.Should().Be("User-agent: *\nDisallow: /private");
    }

    [Fact]
    public async Task PacedRequests_ShouldReserveStartsOneGapApartThroughTheRealLock_AndOverlapInFlight()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var clock = new WaitClock(host.Clock.GetUtcNow());
        var repository = new PostgresFetchHostRepository(source, new UtcClock(clock));
        var gap = TimeSpan.FromMilliseconds(400);
        var starts = new List<DateTimeOffset>();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new ScriptedTransport(async (_, cancellation) =>
        {
            int index;

            lock (starts)
            {
                starts.Add(clock.GetUtcNow());
                index = starts.Count;
            }

            // The first reply waits for the second request to start, so the two overlap in flight.
            if (index == 1)
            {
                firstStarted.TrySetResult();
                await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellation);
            }
            else
                secondStarted.TrySetResult();

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("content") };
        });
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddSingleton<IFetchHostRepository>(repository);
        services.AddSingleton<IFetchTransportFactory>(new Routes(transport));
        services.AddScfdFetching();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        var fetcher = provider.GetRequiredService<IPageFetcher>();

        async Task<FetchOutcomeType> SendAsync()
        {
            return (await fetcher.FetchAsync(new FetchRequest
            {
                Uri = new Uri("https://paced.example/event"), RobotsPolicyType = RobotsPolicyType.Ignore, Pace = new RequestPace { Gap = gap },
            })).OutcomeType;
        }

        var first = SendAsync();
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var second = SendAsync();
        await clock.Waiting.WaitAsync(TimeSpan.FromSeconds(20));

        lock (starts)
            starts.Should().ContainSingle("the second request waits for the start it reserved one gap after the first");

        clock.Advance(gap);

        (await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(20))).Should().OnlyContain(outcome => outcome == FetchOutcomeType.Ok);

        starts.Should().HaveCount(2);
        (starts[1] - starts[0]).Should().Be(gap, "the second start waits for the first reserved gap");

        await using var lease = await repository.AcquireAsync("paced.example", CancellationToken.None);

        lease.State.ConsecutiveFailures.Should().Be(0);
        lease.State.PausedUntil.Should().BeNull();
        (lease.State.NextAllowedAt - clock.GetUtcNow()).Should().Be(gap, "the reserved starts are one gap apart, not stacked");
    }

    [Fact]
    public async Task FetchAsync_ShouldRejectLoopbackThroughTheRealGuardedTransport()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        services.AddKeyedSingleton(ScfdModuleConstants.ServiceKey, source);
        services.AddScfdFetching();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        var response = await provider.GetRequiredService<IPageFetcher>().FetchAsync(new FetchRequest
        {
            Uri = new Uri("http://127.0.0.1:1/private"), RobotsPolicyType = RobotsPolicyType.Ignore,
        });

        response.OutcomeType.Should().Be(FetchOutcomeType.InvalidRedirect);
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);

        return await command.ExecuteScalarAsync();
    }

    /// <summary>A fake clock that tells when a request has started waiting on it for its reserved start.</summary>
    private sealed class WaitClock(DateTimeOffset start) : FakeTimeProvider(start)
    {
        private readonly TaskCompletionSource _waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task Waiting => _waiting.Task;

        public override ITimer CreateTimer(
            TimerCallback callback,
            object? state,
            TimeSpan dueTime,
            TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);

            // Task.Delay hands its own task as the state; a request's deadline is a timer too, and no wait.
            if (state is Task)
                _waiting.TrySetResult();

            return timer;
        }
    }

    private sealed class ScriptedTransport(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> script) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return script(request, cancellationToken);
        }
    }

    private sealed class Routes(HttpMessageHandler handler) : IFetchTransportFactory
    {
        public ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            System.Net.CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IFetchTransportLease>(new Route(new HttpClient(handler, disposeHandler: false), destination));
        }
    }

    private sealed class Route(HttpClient client, Uri origin) : IFetchTransportLease
    {
        public HttpClient Client => client;
        public System.Net.CookieContainer? Cookies => null;
        public bool IsPrivate => false;
        public string RouteKey => "test-route";

        public bool IsAllowed(Uri destination)
        {
            return destination.IdnHost == origin.IdnHost;
        }

        public ValueTask DisposeAsync()
        {
            client.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
