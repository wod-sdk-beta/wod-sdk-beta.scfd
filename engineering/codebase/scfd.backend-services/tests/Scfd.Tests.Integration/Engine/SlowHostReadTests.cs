using System.Collections.Concurrent;
using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>How a run reads a host whose next start is far off: it waits in the queue and loses nothing.</summary>
public sealed class SlowHostReadTests
{
    private const string Host = "mstar.uz";
    private const string Entry = "https://" + Host + "/sitemap.xml";
    private const string First = "https://" + Host + "/events/1";
    private static readonly DateTimeOffset Start = new(2026, 10, 27, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null)]
    [InlineData(3)]
    public async Task Item_ShouldStayQueued_WhileItsHostsNextStartIsOverHalfTheFetchTimeoutAway(int? parallel)
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync(schedules: [FollowUp(parallel, gapMs: null)])).PipelineId;
        Publish(host, 1);
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        await StartAsync(host, pipeline, WorkType.PostFollowUpCapture);
        await host.ExecuteAsync("UPDATE scfd.host_state SET next_allowed_at=@next", ("next", host.Clock.GetUtcNow().AddSeconds(31)));

        (await host.ProcessAsync()).Should().BeFalse("the fetch would refuse a start this far off");
        (await host.ScalarAsync<int>("SELECT attempts FROM scfd.work_item WHERE step='detail'")).Should().Be(0);

        host.Clock.Advance(TimeSpan.FromSeconds(1));

        (await host.ProcessAsync()).Should().BeTrue("the fetch can wait out the rest");
    }

    [Fact]
    public async Task Detail_ShouldWaitAndCountNothing_WhenItsPageWasNeverAskedFor()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        Publish(host, 1);
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        RefuseStart(host, First, TimeSpan.FromSeconds(45), before: null);
        var run = await StartAsync(host, pipeline, WorkType.PostFollowUpCapture);
        int refusals = Math.Max(ScfdEngine.MaxAttemptsPerItem, PostgresDiscoveryRepository.DetailAttemptLimit) + 1;

        for (int refusal = 0; refusal < refusals; refusal++)
        {
            (await host.DrainAsync()).Should().Be(1, "the item is due again only at the start it was given");
            host.Clock.Advance(TimeSpan.FromSeconds(44));
            (await host.ProcessAsync()).Should().BeFalse();
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        var waiting = await ReadAsync(host, run);
        waiting.Status.Should().Be(RunStatus.Running);
        waiting.Failed.Should().Be(0);
        waiting.Pages.Should().Be(0);
        waiting.FetchOutcomeType.Should().BeNull("the host answered nothing, so the run has nothing to report");
        (await host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries")).Should().Be(0);
        (await host.ScalarAsync<bool>("SELECT consecutive_failures=0 AND paused_until IS NULL FROM scfd.host_lane")).Should().BeTrue();
        host.Fetcher.Set(First, Event(1));

        await host.DrainAsync();

        var read = await ReadAsync(host, run);
        read.Status.Should().Be(RunStatus.Completed);
        read.Captured.Should().Be(1);
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("captured");
    }

    [Fact]
    public async Task Detail_ShouldStayPending_WhenItsRunReachesALimitWhileItWaits()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync(limits: new() { MaxDuration = TimeSpan.FromSeconds(30) })).PipelineId;
        Publish(host, 1);
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        RefuseStart(host, First, TimeSpan.FromSeconds(45), () => host.Clock.Advance(TimeSpan.FromSeconds(20)));
        var run = await StartAsync(host, pipeline, WorkType.PostFollowUpCapture);

        await host.DrainAsync();
        host.Clock.Advance(TimeSpan.FromSeconds(45));
        await host.DrainAsync();

        var limited = await ReadAsync(host, run);
        limited.CompletionReasonType.Should().Be(RunReasonType.TimeLimit);
        limited.Failed.Should().Be(0);
        (await host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries")).Should().Be(0);
        host.Fetcher.Set(First, Event(1));
        (await RunAsync(host, pipeline, WorkType.PostFollowUpCapture)).Captured.Should().Be(1, "the next run takes the listing at once");
    }

    [Fact]
    public async Task Check_ShouldNotMoveTheLinkOn_WhenItsPageWasNeverAskedFor()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync(schedules: [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }])).PipelineId;
        Publish(host, 1);
        await RunAsync(host, pipeline, WorkType.Capture);
        RefuseStart(host, First, TimeSpan.FromSeconds(45), before: null);
        host.Clock.Advance(TimeSpan.FromDays(1));
        var run = await StartAsync(host, pipeline, WorkType.Check);

        (await host.DrainAsync()).Should().Be(1);

        (await host.ScalarAsync<int>("SELECT fail_count FROM scfd.link_schedule")).Should().Be(0);
        (await host.ScalarAsync<bool>("SELECT next_check_at<=@now FROM scfd.link_schedule", ("now", host.Clock.GetUtcNow()))).Should().BeTrue();
        host.Fetcher.Set(First, Event(1));
        host.Clock.Advance(TimeSpan.FromSeconds(45));
        await host.DrainAsync();
        (await ReadAsync(host, run)).Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task Detail_ShouldCountAnAttempt_WhenItsHostsRobotsTxtDoesNotAnswer()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        Publish(host, 1);
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        var pause = TimeSpan.FromHours(20);
        host.Fetcher.Set(First, (_, _) => Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.FetchTimeout, RetryAfter = pause }));

        var run = await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);

        run.Status.Should().NotBe(RunStatus.Running, "the page was asked for and failed");
        run.Failed.Should().Be(1);
        run.FetchOutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        (await host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries")).Should().Be(1);
        (await host.ScalarAsync<DateTimeOffset>("SELECT next_detail_at FROM scfd.discoveries"))
            .Should().Be(host.Clock.GetUtcNow() + pause, "the listing is not due while its host is paused");
    }

    [Fact]
    public async Task Run_ShouldEndFailedAfterOneRequest_WhenTheHostsRobotsTxtNeverAnswers()
    {
        var asked = new List<string>();
        await using var host = await EngineHost.StartAsync(services =>
        {
            ReadThroughTheRealFetch(services, TimeProvider.System, request => throw new InvalidOperationException(request.RequestUri!.AbsolutePath));
            services.RemoveAll<IFetchTransportFactory>().AddSingleton<IFetchTransportFactory>(new Silence(asked));
            services.Configure<SourceFetchOptions>(options => options.Timeout = TimeSpan.FromSeconds(2));
        });
        var pipeline = (await host.RegisterAsync()).PipelineId;

        var run = await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        run.Status.Should().Be(RunStatus.Failed);
        run.Failed.Should().Be(1);
        run.FetchOutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        asked.Should().Equal("/robots.txt");
        (await host.ScalarAsync<bool>("SELECT paused_until IS NOT NULL FROM scfd.host_state")).Should().BeTrue();
    }

    [Theory]
    [InlineData("Crawl-delay: 120", 2000, null, 120)]
    [InlineData("Crawl-delay: 120", 2000, 250, 120)]
    [InlineData("Allow: /", 60_000, null, 60)]
    public async Task SlowHost_ShouldBeReadOnePagePerItsPace(string robots, int hostPaceMs, int? gapMs, int seconds)
    {
        var clock = new SkippingClock(Start);
        var starts = new List<(string Path, DateTimeOffset At)>();
        await using var host = await EngineHost.StartAsync(services => ReadThroughTheRealFetch(services, clock, request =>
        {
            string path = request.RequestUri!.AbsolutePath;
            starts.Add((path, clock.GetUtcNow()));

            return path switch
            {
                "/robots.txt" => ("User-agent: *\n" + robots, "text/plain"),
                "/sitemap.xml" => (Listing(3), "application/xml"),
                _ => (Event(int.Parse(path[^1..], System.Globalization.CultureInfo.InvariantCulture)), "text/html"),
            };
        }));
        var pipeline = (await host.RegisterAsync(schedules: [FollowUp(parallel: null, gapMs)])).PipelineId;
        await host.ExecuteAsync("INSERT INTO scfd.host_state(host_key,min_delay_ms,next_allowed_at,updated_at) VALUES(@host,@pace,@now,@now)",
            ("host", Host), ("pace", hostPaceMs), ("now", Start));

        foreach (var kind in new[] { WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture })
        {
            var run = await StartAsync(host, pipeline, kind);
            for (int tick = 0; tick < 200 && (await ReadAsync(host, run)).FinishedAtUtc is null; tick++)
                if (!await host.ProcessAsync())
                    clock.Advance(TimeSpan.FromSeconds(5));

            (await ReadAsync(host, run)).Status.Should().Be(RunStatus.Completed);
        }

        string[] pages = ["/robots.txt", "/sitemap.xml", "/events/1", "/events/2", "/events/3"];
        starts.Select(start => start.Path).Should().BeEquivalentTo(pages, "each page is asked for once");
        starts.Zip(starts.Skip(1), (first, second) => second.At - first.At).Should().OnlyContain(gap => gap == TimeSpan.FromSeconds(seconds));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.discoveries WHERE detail_state='captured' AND detail_attempts=0")).Should().Be(3);
    }

    /// <summary>A second worker process may claim a lane that another just took; the host still sees one pace.</summary>
    [Theory]
    [InlineData(null, null, 2, 2000)]
    [InlineData(null, 250, 2, 250)]
    [InlineData(2, 250, 3, 250)]
    public async Task Claims_ShouldStartAGapApart_WhenWorkersHoldOneMoreItemThanTheLaneAllows(int? parallel, int? gapMs, int held, int milliseconds)
    {
        var requests = new ConcurrentQueue<(DateTime Start, DateTime End)>();
        await using var host = await EngineHost.StartAsync(services => ReadThroughTheRealFetch(services, TimeProvider.System, request =>
        {
            string path = request.RequestUri!.AbsolutePath;

            if (!path.StartsWith("/events/", StringComparison.Ordinal))
                return path == "/robots.txt" ? ("User-agent: *\nAllow: /", "text/plain") : (Listing(3), "application/xml");

            var start = DateTime.UtcNow;
            Thread.Sleep(400);
            requests.Enqueue((start, DateTime.UtcNow));

            return (Event(int.Parse(path[^1..], System.Globalization.CultureInfo.InvariantCulture)), "text/html");
        }));
        var pipeline = (await host.RegisterAsync(schedules: [FollowUp(parallel, gapMs)])).PipelineId;
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        await StartAsync(host, pipeline, WorkType.PostFollowUpCapture);
        // Each claim is hidden from the next one, as it is from a worker whose snapshot is older.
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var claims = new List<ScfdEngine.WorkClaim>();
        while (claims.Count < held)
        {
            claims.Add((await engine.ClaimAsync(parallel > 1 ? ScfdEngine.ClaimPoolType.Parallel : ScfdEngine.ClaimPoolType.Shared, CancellationToken.None))!);
            await host.ExecuteAsync("UPDATE scfd.work_item SET state='done' WHERE state='running'");
        }
        await host.ExecuteAsync("UPDATE scfd.work_item SET state='running' WHERE state='done' AND lease_owner IS NOT NULL");

        await Task.WhenAll(claims.Select(claim => Task.Run(async () =>
        {
            using var worker = host.Services.CreateScope();
            await worker.ServiceProvider.GetRequiredService<ScfdEngine>().ExecuteAsync(claim, CancellationToken.None);
        })));

        var sent = requests.OrderBy(request => request.Start).ToArray();
        sent.Should().HaveCount(held);
        // A request leaves a moment after its turn starts, which the tolerance covers.
        sent.Zip(sent.Skip(1), (first, second) => second.Start - first.Start).Should().OnlyContain(gap => gap >= TimeSpan.FromMilliseconds(milliseconds - 50));
        if (gapMs is null)
            sent.Zip(sent.Skip(1), (first, second) => second.Start - first.End).Should().OnlyContain(gap => gap >= TimeSpan.FromMilliseconds(milliseconds - 50),
                "an unpaced request keeps the host to itself until its reply");
    }

    /// <summary>Replaces the fixture's fetcher by the real one, over the engine's store and scripted replies.</summary>
    private static void ReadThroughTheRealFetch(IServiceCollection services, TimeProvider clock,
        Func<HttpRequestMessage, (string Body, string ContentType)> reply)
    {
        services.RemoveAll<IPageFetcher>().RemoveAll<IFetchClientFactory>().RemoveAll<IChallengeDetector>();
        services.AddSingleton(clock).AddSingleton<IFetchTransportFactory>(new Routes(reply));
        services.AddScfdFetching();
        services.Configure<ScfdEngineOptions>(options => options.LeaseDuration = TimeSpan.FromMinutes(3));
    }

    private static void RefuseStart(EngineHost host, string url, TimeSpan wait, Action? before) => host.Fetcher.Set(url, (_, _) =>
    {
        before?.Invoke();

        return Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.FetchTimeout, RetryAfter = wait, IsDeferred = true });
    });

    private static void Publish(EngineHost host, int events)
    {
        host.Fetcher.Set(Entry, Listing(events), "application/xml");
        for (int index = 1; index <= events; index++)
            host.Fetcher.Set($"https://{Host}/events/{index}", Event(index));
    }

    private static ScheduleDeclaration FollowUp(int? parallel, int? gapMs) => new()
    {
        Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 10, Parallel = parallel, GapMs = gapMs },
    };

    private static string Listing(int events) =>
        "<urlset>" + string.Concat(Enumerable.Range(1, events).Select(index => $"<url><loc>https://{Host}/events/{index}</loc></url>")) + "</urlset>";

    private static string Event(int index) => $$"""
        <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
        "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
        """;

    private static async Task<Guid> StartAsync(EngineHost host, Guid pipeline, WorkType kind)
    {
        using var scope = host.Services.CreateScope();

        return EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, kind)).Id;
    }

    private static async Task<RunModel> ReadAsync(EngineHost host, Guid run)
    {
        using var scope = host.Services.CreateScope();

        return EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().GetAsync(run));
    }

    private static async Task<RunModel> RunAsync(EngineHost host, Guid pipeline, WorkType kind)
    {
        var run = await StartAsync(host, pipeline, kind);
        await host.DrainAsync();

        return await ReadAsync(host, run);
    }

    /// <summary>Moves on by each wait that starts on it, so a paced fetch waits no real time.</summary>
    private sealed class SkippingClock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset now = start;

        public override DateTimeOffset GetUtcNow() => now;

        internal void Advance(TimeSpan step) => now += step;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            // Task.Delay hands its own task as the state; a deadline's timer is no wait and keeps real time.
            if (dueTime <= TimeSpan.Zero || state is not Task)
                return base.CreateTimer(callback, state, dueTime, period);

            Advance(dueTime);

            return base.CreateTimer(callback, state, TimeSpan.Zero, period);
        }
    }

    private sealed class Routes(Func<HttpRequestMessage, (string Body, string ContentType)> reply) : HttpMessageHandler, IFetchTransportFactory
    {
        public ValueTask<IFetchTransportLease> AcquireAsync(Uri destination, CookieContainer? runCookies = null, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<IFetchTransportLease>(new Route(new HttpClient(this, disposeHandler: false)));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (body, contentType) = reply(request);

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, contentType) });
        }
    }

    /// <summary>A host that takes every request and answers none.</summary>
    private sealed class Silence(List<string> asked) : HttpMessageHandler, IFetchTransportFactory
    {
        public ValueTask<IFetchTransportLease> AcquireAsync(Uri destination, CookieContainer? runCookies = null, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<IFetchTransportLease>(new Route(new HttpClient(this, disposeHandler: false)));

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            asked.Add(request.RequestUri!.AbsolutePath);
            await Task.Delay(Timeout.Infinite, cancellationToken);

            throw new InvalidOperationException("Only the read's deadline ends this request.");
        }
    }

    private sealed class Route(HttpClient client) : IFetchTransportLease
    {
        public HttpClient Client => client;
        public CookieContainer? Cookies => null;
        public bool IsPrivate => false;
        public string RouteKey => "test-route";
        public bool IsAllowed(Uri destination) => destination.IdnHost == Host;

        public ValueTask DisposeAsync()
        {
            client.Dispose();

            return ValueTask.CompletedTask;
        }
    }
}
