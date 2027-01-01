using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What a run's request budget holds back inside one step, read through the real fetch.</summary>
public sealed class RunRequestBudgetTests
{
    private const string Robots = "/robots.txt";
    private const string Entry = "/sitemap.xml";
    private const string Detail = "/events/1";

    [Theory]
    [InlineData(WorkType.PostPreviewCapture, "", 1, Robots)]
    [InlineData(WorkType.PostPreviewCapture, Robots, 3, Robots, Robots + "?hop=1", Robots + "?hop=2")]
    [InlineData(WorkType.PostPreviewCapture, Robots + " " + Entry, 7, Robots, Robots + "?hop=1", Robots + "?hop=2", Robots + "?hop=3", Robots + "?hop=4", Robots + "?hop=5", Entry)]
    [InlineData(WorkType.PostPreviewCapture, Entry, 3, Robots, Entry, Entry + "?hop=1")]
    [InlineData(WorkType.Capture, Detail, 5, Robots, Entry, Detail, Detail + "?hop=1", Detail + "?hop=2")]
    public async Task Run_ShouldSendNoRequestPastItsBudget_WhenOneStepNeedsSeveral(
        WorkType type,
        string redirected,
        int budget,
        params string[] sent)
    {
        var site = new Site { Redirected = redirected };
        await using var host = await StartAsync(site, budget: null);
        var pipeline = (await host.RegisterAsync(limits: new() { MaxRequests = budget })).PipelineId;

        var run = await RunAsync(host, pipeline, type);

        site.Sent.Should().Equal(sent);
        (run.Requests, run.Status, run.CompletionReasonType, run.Failed).Should().Be((budget, RunStatus.Partial, (RunReasonType?)RunReasonType.RequestLimit, 0));
    }

    [Theory]
    [InlineData(WorkType.PostPreviewCapture, Entry)]
    [InlineData(WorkType.PostFollowUpCapture, Detail)]
    [InlineData(WorkType.Check, Detail)]
    public async Task Item_ShouldWaitForTheNextRunUnblamed_WhenTheBudgetEndsInsideItsStep(WorkType type, string redirected)
    {
        var site = new Site();
        await using var host = await StartAsync(site, budget: 4);
        var pipeline = (await host.RegisterAsync(schedules: [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }])).PipelineId;
        if (type != WorkType.PostPreviewCapture)
            await RunAsync(host, pipeline, type == WorkType.Check ? WorkType.Capture : WorkType.PostPreviewCapture);
        site.Clock.Advance(TimeSpan.FromDays(1)); // The link is due for its check.
        site.Redirected = redirected;

        var stopped = await RunAsync(host, pipeline, type);

        (stopped.Requests, stopped.CompletionReasonType, stopped.Failed, stopped.FetchOutcomeType).Should().Be((4, (RunReasonType?)RunReasonType.RequestLimit, 0, (FetchOutcomeType?)null));
        (await host.ScalarAsync<string>("SELECT string_agg(state,' ') FROM scfd.work_item WHERE run_id=@run", ("run", stopped.Id))).Should().Be("blocked", "a run's end leaves its open items");
        (await host.ScalarAsync<int>("SELECT COALESCE((SELECT max(detail_attempts) FROM scfd.discoveries),0)+COALESCE((SELECT max(fail_count) FROM scfd.link_schedule),0)")).Should().Be(0);
        (await host.ScalarAsync<int>("SELECT max(consecutive_failures) FROM scfd.host_lane")).Should().Be(0, "the host refused nothing");
        site.Redirected = string.Empty;
        (await RunAsync(host, pipeline, type)).Status.Should().Be(RunStatus.Completed, "the next run reads the page");
    }

    [Theory]
    [InlineData(WorkType.PostPreviewCapture, Entry)]
    [InlineData(WorkType.Check, Detail)]
    public async Task Item_ShouldFail_WhenASecondWholeRunCannotReadIt(WorkType type, string redirected)
    {
        var site = new Site();
        await using var host = await StartAsync(site, budget: null);
        var pipeline = (await host.RegisterAsync(schedules: [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }])).PipelineId;
        await RunAsync(host, pipeline, WorkType.Capture);
        site.Clock.Advance(TimeSpan.FromDays(1)); // The link is due for its check, and the robots are read again.
        site.Redirected = redirected;
        host.Services.GetRequiredService<IOptions<ScfdEngineOptions>>().Value.MaxRequests = 2;

        var first = await RunAsync(host, pipeline, type);
        site.Clock.Advance(TimeSpan.FromMinutes(5));
        var second = await RunAsync(host, pipeline, type);

        (first.Requests, first.Status, first.Failed).Should().Be((2, RunStatus.Partial, 0), "the next run has the robots already");
        (second.Requests, second.Status, second.Failed).Should().Be((2, RunStatus.Failed, 1), "no run may send the six requests it needs");
        second.Message!.Should().Be("The request budget was spent before the page was read.");
    }

    [Fact]
    public async Task Run_ShouldEndWithoutARequest_WhenItsBudgetWasSpentBetweenItsSteps()
    {
        var site = new Site();
        await using var host = await StartAsync(site, budget: 4);
        var pipeline = (await host.RegisterAsync()).PipelineId;
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline));
        await host.ExecuteAsync("UPDATE scfd.runs SET requests=4"); // As late results of lost claims do.

        await host.DrainAsync();

        site.Sent.Should().BeEmpty();
        var run = EngineHost.Data(await runs.GetAsync(queued.Id));
        (run.Status, run.CompletionReasonType, run.Failed).Should().Be((RunStatus.Partial, (RunReasonType?)RunReasonType.RequestLimit, 0));
    }

    [Fact]
    public async Task Claims_ShouldShareTheBudget_WhenARunReadsInParallel()
    {
        await using var host = await StartAsync(new Site { Details = 4 }, budget: 5);
        var pipeline = (await host.RegisterAsync(schedules:
            [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4, Parallel = 3 } }])).PipelineId;
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, WorkType.PostFollowUpCapture));
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

        var claims = new List<ScfdEngine.WorkClaim>();
        while (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Parallel, CancellationToken.None) is { } claim)
            claims.Add(claim);

        claims.Select(claim => claim.RequestsLeft).Should().Equal([5, 4, 3], "each item under way is about to send one");
    }

    private static Task<EngineHost> StartAsync(Site site, int? budget)
    {
        return EngineHost.StartAsync(services =>
        {
            services.RemoveAll<IPageFetcher>().RemoveAll<IFetchClientFactory>().RemoveAll<IChallengeDetector>();
            services.AddSingleton<TimeProvider>(site.Clock).AddSingleton<IFetchTransportFactory>(site);
            services.AddScfdFetching();
            services.Configure<ScfdEngineOptions>(options =>
            {
                options.LeaseDuration = TimeSpan.FromMinutes(3);
                options.MaxRequests = budget ?? options.MaxRequests;
            });
        });
    }

    private static async Task<RunModel> RunAsync(
        EngineHost host,
        Guid pipeline,
        WorkType type)
    {
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, type));
        await host.DrainAsync();

        return EngineHost.Data(await runs.GetAsync(queued.Id));
    }

    /// <summary>Answers a site of events, some addresses of which redirect five times before they answer.</summary>
    private sealed class Site : HttpMessageHandler, IFetchTransportFactory
    {
        private const int Hops = 5;

        internal SkippingClock Clock { get; } = new(new(2026, 10, 27, 10, 0, 0, TimeSpan.Zero));
        internal string Redirected { get; set; } = string.Empty;
        internal int Details { get; init; } = 1;
        internal List<string> Sent { get; } = [];

        public ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IFetchTransportLease>(new Lease(new HttpClient(this, disposeHandler: false)));
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            Sent.Add(uri.PathAndQuery);
            int hop = uri.Query.Length == 0 ? 0 : uri.Query[^1] - '0';
            if (Redirected.Split(' ').Contains(uri.AbsolutePath) && hop < Hops)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri(uri, $"?hop={hop + 1}") } });

            var (body, contentType) = uri.AbsolutePath switch
            {
                Robots => ("User-agent: *\nAllow: /", "text/plain"),
                Entry => ("<urlset>" + string.Concat(Enumerable.Range(1, Details).Select(index => $"<url><loc>https://mstar.uz/events/{index}</loc></url>"))
                    + "</urlset>", "application/xml"),
                _ => ("""
                    <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
                    "name":"The fixture","description":"An event with music.","startDate":"2026-11-01T19:00:00+05:00"}</script></html>
                    """, "text/html"),
            };

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, contentType) });
        }
    }

    private sealed class Lease(HttpClient client) : IFetchTransportLease
    {
        public HttpClient Client => client;
        public CookieContainer? Cookies => null;
        public bool IsPrivate => false;
        public string RouteKey => "site";

        public bool IsAllowed(Uri destination)
        {
            return true;
        }

        public ValueTask DisposeAsync()
        {
            client.Dispose();

            return ValueTask.CompletedTask;
        }
    }
}
