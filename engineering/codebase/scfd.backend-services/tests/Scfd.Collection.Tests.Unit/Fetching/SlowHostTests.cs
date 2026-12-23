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
        var starts = Serve(host, "User-agent: *\nCrawl-delay: 120\nAllow: /", redirected: null);

        for (int page = 0; page < 5; page++)
        {
            (await host.Fetcher.FetchAsync(Request(paced, robots: true))).OutcomeType.Should().Be(FetchOutcomeType.Ok);

            var early = await host.Fetcher.FetchAsync(Request(paced, robots: true)).WaitAsync(TimeSpan.FromSeconds(10));

            early.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
            early.RetryAfter.Should().Be(TimeSpan.FromSeconds(120));
            host.Clock.Now += early.RetryAfter!.Value;
        }

        starts.Select(start => start.Path).Should().Equal("/robots.txt", "/event", "/event", "/event", "/event", "/event");
        starts.Skip(1).Zip(starts.Skip(2), (first, second) => second.At - first.At).Should().OnlyContain(gap => gap == TimeSpan.FromSeconds(120));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldStillReadPages_WhenTheCrawlDelayIsAsLongAsRobotsIsKept(bool paced)
    {
        var host = new FetchTestHost();
        var starts = Serve(host, "User-agent: *\nCrawl-delay: 86400\nAllow: /", redirected: null);

        for (int day = 0; day < 7; day++)
        {
            await host.Fetcher.FetchAsync(Request(paced, robots: true)).WaitAsync(TimeSpan.FromSeconds(10));
            host.Clock.Now += Day;
        }

        starts.Count(start => start.Path == "/event").Should().BeGreaterThanOrEqualTo(4, "robots.txt does not take every start");
        starts.Skip(1).Zip(starts.Skip(2), (first, second) => second.At - first.At).Should().OnlyContain(gap => gap == Day);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldKeepTheRobotsItRead_WhenThePageHasToWait(bool paced)
    {
        var host = new FetchTestHost();
        host.Hosts.State.CrawlDelaySeconds = 60;
        var starts = Serve(host, "User-agent: *\nCrawl-delay: 60\nAllow: /", redirected: null);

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
        var starts = Serve(host, string.Empty, redirected: null);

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
        bool paced, bool ownRobots, int gapSeconds, FetchOutcomeType expected, int requests)
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        host.Hosts.State.MinimumDelayMilliseconds = gapSeconds * 1000;
        // Either the page redirects, or its robots are read for this fetch alone.
        var starts = Serve(host, "User-agent: *\nAllow: /", ownRobots ? null : "/event");

        var result = await host.Fetcher.FetchAsync(Request(paced, ownRobots) with { Cookies = ownRobots ? new CookieContainer() : null });

        result.OutcomeType.Should().Be(expected);
        result.RetryAfter.Should().BeNull("another fetch would send the same request and get no further");
        starts.Should().HaveCount(requests);
        host.Hosts.State.PausedUntil.Should().BeNull();
        host.Hosts.State.NextAllowedAt.Should().Be(starts[^1].At.AddSeconds(gapSeconds));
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
        var read = await host.Fetcher.FetchAsync(Request(paced, robots: true));

        waiting.RetryAfter.Should().Be(TimeSpan.FromSeconds(40), "the rules it read are kept, so the page alone is left to read");
        read.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        starts.Select(start => start.Path).Should().Equal("/robots.txt", "/moved", "/event");
    }

    /// <summary>Answers robots with the given body, one path with a redirect, the rest with a page.</summary>
    private static List<(string Path, DateTimeOffset At)> Serve(FetchTestHost host, string robots, string? redirected)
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

    private static FetchRequest Request(bool paced, bool robots) => new()
    {
        Uri = new Uri("https://example.com/event"), Pace = paced ? new RequestPace() : null,
        RobotsPolicyType = robots ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore,
    };
}
