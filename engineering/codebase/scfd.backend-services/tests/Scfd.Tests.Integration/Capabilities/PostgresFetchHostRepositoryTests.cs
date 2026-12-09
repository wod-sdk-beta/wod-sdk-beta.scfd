using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Capabilities;

public sealed class PostgresFetchHostRepositoryTests
{
    [Fact]
    public async Task AcquireAsync_ShouldKeepHostStateAnd304Content_AcrossLeaseOwners()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var firstRepository = new PostgresFetchHostRepository(source, host.Clock);
        var due = host.Clock.GetUtcNow().AddMinutes(30);
        await using (var first = await firstRepository.AcquireAsync("example.com", CancellationToken.None))
        {
            first.State.NextAllowedAt = due;
            first.State.PausedUntil = due;
            first.State.PauseReason = "Challenge";
            first.State.RobotsBody = "User-agent: *\nDisallow: /private";
            first.State.RobotsOrigin = "https://example.com";
            first.State.RobotsStatus = 200;
            first.State.RobotsCachedAt = host.Clock.GetUtcNow();
            await first.SaveAsync(CancellationToken.None);
            await first.SaveValidatorsAsync("https://example.com/event", new("\"v1\"", host.Clock.GetUtcNow(), Encoding.UTF8.GetBytes("event"), "text/html; charset=utf-8"), CancellationToken.None);
        }

        await using var second = await new PostgresFetchHostRepository(source, host.Clock).AcquireAsync("example.com", CancellationToken.None);

        second.State.NextAllowedAt.Should().Be(due);
        second.State.PausedUntil.Should().Be(due);
        second.State.RobotsOrigin.Should().Be("https://example.com");

        var validators = await second.GetValidatorsAsync("https://example.com/event", CancellationToken.None);

        validators!.ETag.Should().Be("\"v1\"");
        Encoding.UTF8.GetString(validators.Body!).Should().Be("event");
    }

    [Fact]
    public async Task AcquireAsync_ShouldReadTheNearestParentHostPolicy()
    {
        await using var host = await ModuleHost.StartAsync();
        await host.ScalarAsync<int>(
            """
            WITH inserted AS (INSERT INTO scfd.host_policies(host_key, permission, updated_at)
                VALUES ('example.com', 'denied', now()) RETURNING 1) SELECT count(*)::integer FROM inserted
            """);
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        await using var lease = await new PostgresFetchHostRepository(source, host.Clock).AcquireAsync("events.example.com", CancellationToken.None);

        lease.State.PolicyPermission.Should().Be("denied");
    }

    [Fact]
    public async Task AcquireAsync_ShouldReleaseTheAdvisoryLock_WhenAWaitIsCancelled()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var repository = new PostgresFetchHostRepository(source, host.Clock);
        await using (var first = await repository.AcquireAsync("example.com", CancellationToken.None))
        {
            using var cancellation = new CancellationTokenSource();
            var waiting = repository.AcquireAsync("example.com", cancellation.Token);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var next = await repository.AcquireAsync("example.com", timeout.Token);

        next.State.Permission.Should().Be("open");
    }

    [Fact]
    public async Task PacedRequests_ShouldReserveStartsOneGapApartThroughTheRealLock_AndOverlapInFlight()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        var clock = new WaitClock(host.Clock.GetUtcNow());
        var repository = new PostgresFetchHostRepository(source, clock);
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

            // The first reply waits for the second request to start, so the two overlap in flight; with the lock held through a
            // request the second could never start while the first waits.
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

        async Task<FetchOutcomeType> SendAsync() => (await fetcher.FetchAsync(new FetchRequest
        {
            Uri = new Uri("https://paced.example/event"), RobotsPolicyType = RobotsPolicyType.Ignore, Pace = new RequestPace { Gap = gap },
        })).OutcomeType;

        var first = SendAsync();
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(20));
        var second = SendAsync();
        await clock.Waiting.WaitAsync(TimeSpan.FromSeconds(20));

        lock (starts)
            starts.Should().ContainSingle("the second request waits for the start it reserved one gap after the first");

        clock.Advance(gap);

        (await Task.WhenAll(first, second)).Should().OnlyContain(outcome => outcome == FetchOutcomeType.Ok);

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

    /// <summary>A fake clock that tells when a request has started waiting on it for its reserved start.</summary>
    private sealed class WaitClock(DateTimeOffset start) : FakeTimeProvider(start)
    {
        private readonly TaskCompletionSource waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task Waiting => waiting.Task;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            waiting.TrySetResult();

            return timer;
        }
    }

    private sealed class ScriptedTransport(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> script) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            script(request, cancellationToken);
    }

    private sealed class Routes(HttpMessageHandler handler) : IFetchTransportFactory
    {
        public ValueTask<IFetchTransportLease> AcquireAsync(Uri destination, System.Net.CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<IFetchTransportLease>(new Route(new HttpClient(handler, disposeHandler: false), destination));
    }

    private sealed class Route(HttpClient client, Uri origin) : IFetchTransportLease
    {
        public HttpClient Client => client;
        public System.Net.CookieContainer? Cookies => null;
        public bool IsPrivate => false;
        public string RouteKey => "test-route";
        public bool IsAllowed(Uri destination) => destination.IdnHost == origin.IdnHost;
        public ValueTask DisposeAsync()
        {
            client.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
