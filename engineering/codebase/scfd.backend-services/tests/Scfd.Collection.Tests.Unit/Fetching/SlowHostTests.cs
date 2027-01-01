using System.Net;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Pins the slow host: a start too far off is refused unsent, and the host is still read.</summary>
public sealed class SlowHostTests
{
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task FetchAsync_ShouldRefuseAtOnceAndKeepTheNextStart_WhenItIsHalfTheDeadlineAway(bool paced, bool robots)
    {
        var host = new FetchTestHost();
        var next = host.Clock.Now + host.Options.Timeout / 2;
        host.Hosts.State.NextAllowedAt = next;

        var result = await host.Fetcher.FetchAsync(Request(paced, robots)).WaitAsync(TimeSpan.FromSeconds(10));

        result.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        result.RetryAfter.Should().Be(TimeSpan.FromSeconds(30));
        result.IsDeferred.Should().BeTrue();
        result.ResourceUsage.Requests.Should().Be(0);
        host.Transport.Requests.Should().BeEmpty();
        host.Hosts.State.NextAllowedAt.Should().Be(next, "a request that is not sent takes no start from the others");
        host.Hosts.State.PausedUntil.Should().BeNull("a slow pace is no fault of the host");
        host.Hosts.State.ConsecutiveFailures.Should().Be(0);
        host.Hosts.Disposals.Should().Be(host.Hosts.Acquisitions);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldCountTheWaitForTheHostsLock_WhenItJudgesAStart(bool paced)
    {
        var host = new FetchTestHost();
        var held = await host.Hosts.AcquireAsync("example.com", CancellationToken.None);
        var fetch = host.Fetcher.FetchAsync(Request(paced, robots: false));
        host.Clock.Now += TimeSpan.FromSeconds(20);
        host.Hosts.State.NextAllowedAt = host.Clock.Now.AddSeconds(15);
        await held.DisposeAsync();

        var result = await fetch.WaitAsync(TimeSpan.FromSeconds(10));

        result.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        result.RetryAfter.Should().Be(TimeSpan.FromSeconds(15));
        host.Transport.Requests.Should().BeEmpty("the reply would get 25 of the 60 seconds");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldReadOnePagePerCrawlDelay_WhenItIsLongerThanTheDeadline(bool paced)
    {
        var host = new FetchTestHost();
        var starts = Serve(host, "User-agent: *\nCrawl-delay: 120\nAllow: /", null);

        for (int page = 0; page < 5; page++)
        {
            (await ReadAsync(host, Request(paced, robots: true), asks: 2)).OutcomeType.Should().Be(FetchOutcomeType.Ok);

            var early = await host.Fetcher.FetchAsync(Request(paced, robots: true)).WaitAsync(TimeSpan.FromSeconds(10));

            early.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
            early.RetryAfter.Should().Be(TimeSpan.FromSeconds(120));
            host.Clock.Now += early.RetryAfter!.Value;
        }

        starts.Select(start => start.Path).Should().Equal("/robots.txt", "/event", "/event", "/event", "/event", "/event");
        starts.Zip(starts.Skip(1), (first, second) => second.At - first.At).Should().OnlyContain(gap => gap == TimeSpan.FromSeconds(120));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldStillReadPages_WhenTheCrawlDelayIsAsLongAsRobotsIsKept(bool paced)
    {
        var host = new FetchTestHost();
        var starts = Serve(host, "User-agent: *\nCrawl-delay: 86400\nAllow: /", null);

        for (int day = 0; day < 7; day++)
        {
            await host.Fetcher.FetchAsync(Request(paced, robots: true)).WaitAsync(TimeSpan.FromSeconds(10));
            host.Clock.Now += Day;
        }

        starts.Count(start => start.Path == "/event").Should().BeGreaterThanOrEqualTo(3, "robots.txt does not take every start");
        starts.Zip(starts.Skip(1), (first, second) => second.At - first.At).Should().OnlyContain(gap => gap == Day);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldKeepTheRobotsItRead_WhenThePageHasToWait(bool paced)
    {
        var host = new FetchTestHost();
        host.Hosts.State.CrawlDelaySeconds = 60;
        var starts = Serve(host, "User-agent: *\nCrawl-delay: 60\nAllow: /", null);

        var waiting = await host.Fetcher.FetchAsync(Request(paced, robots: true)).WaitAsync(TimeSpan.FromSeconds(10));
        host.Clock.Now += TimeSpan.FromMinutes(1);
        var read = await host.Fetcher.FetchAsync(Request(paced, robots: true));

        waiting.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        waiting.RetryAfter.Should().Be(TimeSpan.FromMinutes(1));
        read.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        starts.Select(start => start.Path).Should().Equal("/robots.txt", "/event");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldWaitForItsStart_WhenItLeavesTheReplyHalfTheDeadline(bool paced)
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        var due = host.Clock.Now.AddSeconds(29);
        host.Hosts.State.NextAllowedAt = due;
        var starts = Serve(host, string.Empty, null);

        (await host.Fetcher.FetchAsync(Request(paced, robots: false))).OutcomeType.Should().Be(FetchOutcomeType.Ok);

        starts.Should().Equal(("/event", due));
    }

    [Theory]
    [InlineData(false, false, 40, FetchOutcomeType.Ok, 2)]
    [InlineData(true, false, 40, FetchOutcomeType.Ok, 2)]
    [InlineData(false, false, 60, FetchOutcomeType.FetchTimeout, 1)]
    [InlineData(true, false, 60, FetchOutcomeType.FetchTimeout, 1)]
    [InlineData(false, true, 40, FetchOutcomeType.Ok, 2)]
    [InlineData(true, true, 60, FetchOutcomeType.FetchTimeout, 1)]
    public async Task FetchAsync_ShouldUseItsWholeDeadlineAndNameNoWait_WhenAnotherFetchWouldRepeatItsRequest(
        bool paced,
        bool ownRobots,
        int gapSeconds,
        FetchOutcomeType expected,
        int requests)
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        host.Hosts.State.MinimumDelayMilliseconds = gapSeconds * 1000;
        // Either the page redirects, or its robots are read for this fetch alone.
        var starts = Serve(host, "User-agent: *\nAllow: /", ownRobots ? null : "/event");

        var result = await host.Fetcher.FetchAsync(Request(paced, ownRobots) with { Cookies = ownRobots ? new CookieContainer() : null });

        result.OutcomeType.Should().Be(expected);
        result.RetryAfter.Should().BeNull("another fetch would send the same request and get no further");
        result.IsDeferred.Should().BeFalse();
        starts.Should().HaveCount(requests);
        host.Hosts.State.PausedUntil.Should().BeNull();
        host.Hosts.State.NextAllowedAt.Should().Be(starts[^1].At.AddSeconds(gapSeconds));
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 25)]
    [InlineData(true, 30)]
    public async Task FetchAsync_ShouldNameAWait_WhenAPageMovedToHttpsAfterItReadNewRobots(bool paced, int gapSeconds)
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        host.Hosts.State.MinimumDelayMilliseconds = gapSeconds * 1000;
        host.Transport.SendOverride = (request, _) =>
        {
            var uri = request.RequestUri!;
            var reply = FetchTestHost.Response(body: uri.AbsolutePath == "/robots.txt" ? "User-agent: *\nAllow: /" : "content");
            if (uri is { Scheme: "http", AbsolutePath: "/event" })
            {
                reply.StatusCode = HttpStatusCode.MovedPermanently;
                reply.Headers.Location = new Uri("https://example.com/event");
            }

            return Task.FromResult(reply);
        };
        var request = Request(paced, robots: true) with { Uri = new Uri("http://example.com/event") };

        var waiting = await host.Fetcher.FetchAsync(request);
        var read = await ReadAsync(host, request, asks: 3);

        waiting.IsDeferred.Should().BeTrue("the robots it read are kept, so the next fetch has less to send");
        read.OutcomeType.Should().Be(FetchOutcomeType.Ok);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldReadThePageNext_WhenItsRobotsRedirected(bool paced)
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        host.Hosts.State.MinimumDelayMilliseconds = 40_000;
        var starts = Serve(host, "User-agent: *\nAllow: /", "/robots.txt");

        var waiting = await host.Fetcher.FetchAsync(Request(paced, robots: true));
        host.Clock.Now += TimeSpan.FromSeconds(40);
        var read = await ReadAsync(host, Request(paced, robots: true), asks: 2);

        waiting.RetryAfter.Should().Be(TimeSpan.FromSeconds(40), "the redirect it read is kept, so its target and the page are left to read");
        read.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        starts.Select(start => start.Path).Should().Equal("/robots.txt", "/moved", "/event");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldKeepTheCrawlDelayBetweenRobotsAndTheFirstPage(bool paced)
    {
        var host = new FetchTestHost();
        var starts = Serve(host, "User-agent: *\nCrawl-delay: 120\nAllow: /", null);

        (await ReadAsync(host, Request(paced, robots: true), asks: 3)).OutcomeType.Should().Be(FetchOutcomeType.Ok);

        starts.Select(start => start.Path).Should().Equal("/robots.txt", "/event");
        (starts[1].At - starts[0].At).Should().Be(TimeSpan.FromSeconds(120), "the delay robots.txt asks for binds the very next request");
    }

    [Theory]
    [InlineData(false, 60)]
    [InlineData(true, 60)]
    [InlineData(false, 90)]
    public async Task FetchAsync_ShouldFinishARobotsRedirect_WhenTheGapIsAsLongAsTheDeadline(bool paced, int gapSeconds)
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        host.Hosts.State.MinimumDelayMilliseconds = gapSeconds * 1000;
        var starts = Serve(host, "User-agent: *\nAllow: /", "/robots.txt");

        (await ReadAsync(host, Request(paced, robots: true), asks: 4)).OutcomeType.Should().Be(FetchOutcomeType.Ok);

        starts.Select(start => start.Path).Should().Equal("/robots.txt", "/moved", "/event");
        starts.Zip(starts.Skip(1), (first, second) => second.At - first.At).Should().OnlyContain(gap => gap == TimeSpan.FromSeconds(gapSeconds));
    }

    [Fact]
    public async Task FetchAsync_ShouldKeepTheRobotsOfEachOrigin_WhenTwoSchemesShareAHost()
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        host.Hosts.State.MinimumDelayMilliseconds = 40_000;
        var starts = Serve(host, "User-agent: *\nAllow: /", null);
        var late = TimeSpan.FromSeconds(11);
        var due = new Dictionary<string, DateTimeOffset?> { ["http"] = host.Clock.Now - late, ["https"] = host.Clock.Now };

        // A busy queue asks for each item again eleven seconds after the time its refusal named.
        for (int ask = 0; ask < 12 && due.Values.Any(at => at is not null); ask++)
        {
            var (scheme, at) = due.Where(item => item.Value is not null).MinBy(item => item.Value);
            if (at + late > host.Clock.Now)
                host.Clock.Now = at!.Value + late;
            var result = await host.Fetcher.FetchAsync(Request(paced: false, robots: true) with { Uri = new Uri($"{scheme}://example.com/event") })
                .WaitAsync(TimeSpan.FromSeconds(10));
            due[scheme] = result.OutcomeType == FetchOutcomeType.Ok ? null : host.Clock.Now + result.RetryAfter!.Value;
        }

        due.Values.Should().OnlyContain(at => at == null, "both pages were read");
        starts.Count(start => start.Path == "/robots.txt").Should().Be(2, "each origin's rules are read once");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldNameAWait_WhenItsDeadlineEndsWhileTheHostIsLocked(bool paced)
    {
        var host = new FetchTestHost();
        host.Options.Timeout = TimeSpan.FromMilliseconds(300);
        host.Options.MinimumDelay = TimeSpan.FromSeconds(2);
        await using var held = await host.Hosts.AcquireAsync("example.com", CancellationToken.None);

        var result = await host.Fetcher.FetchAsync(Request(paced, robots: false)).WaitAsync(TimeSpan.FromSeconds(10));

        result.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        result.IsDeferred.Should().BeTrue("the page was not asked for");
        result.RetryAfter.Should().Be(host.Options.MinimumDelay, "a host whose next start is unknown is not asked again at once");
        host.Transport.Requests.Should().BeEmpty();
    }

    /// <summary>Asks for a page until it is read, moving the clock on by each wait a refusal names.</summary>
    private static async Task<FetchResponse> ReadAsync(
        FetchTestHost host,
        FetchRequest request,
        int asks)
    {
        var result = await host.Fetcher.FetchAsync(request).WaitAsync(TimeSpan.FromSeconds(10));

        for (int ask = 1; ask < asks && result is { OutcomeType: FetchOutcomeType.FetchTimeout, RetryAfter: { } wait }; ask++)
        {
            host.Clock.Now += wait;
            result = await host.Fetcher.FetchAsync(request).WaitAsync(TimeSpan.FromSeconds(10));
        }

        return result;
    }

    /// <summary>Answers robots with the given body, one path with a redirect, the rest with a page.</summary>
    private static List<(string Path, DateTimeOffset At)> Serve(
        FetchTestHost host,
        string robots,
        string? redirected)
    {
        var starts = new List<(string Path, DateTimeOffset At)>();
        host.Transport.SendOverride = (request, _) =>
        {
            string path = request.RequestUri!.AbsolutePath;
            starts.Add((path, host.Clock.Now));
            var reply = FetchTestHost.Response(path == redirected ? HttpStatusCode.MovedPermanently : HttpStatusCode.OK,
                path == "/robots.txt" || redirected == "/robots.txt" && path == "/moved" ? robots : "content");
            if (path == redirected)
                reply.Headers.Location = new Uri("/moved", UriKind.Relative);

            return Task.FromResult(reply);
        };

        return starts;
    }

    private static FetchRequest Request(bool paced, bool robots)
    {
        return new()
        {
            Uri = new Uri("https://example.com/event"), Pace = paced ? new RequestPace() : null,
            RobotsPolicyType = robots ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore,
        };
    }
}
