using System.Net;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Pins a <c>Retry-After</c> on the answers a fetch goes on from: robots.txt and a redirect.</summary>
public sealed class RetryAfterTests
{
    private static readonly TimeSpan Long = TimeSpan.FromHours(2);

    [Theory]
    [InlineData(HttpStatusCode.OK, FetchOutcomeType.FetchTimeout, true)]
    [InlineData(HttpStatusCode.NotFound, FetchOutcomeType.FetchTimeout, true)]
    [InlineData(HttpStatusCode.MovedPermanently, FetchOutcomeType.FetchTimeout, true)]
    [InlineData(HttpStatusCode.Unauthorized, FetchOutcomeType.RobotsDisallowed, false)]
    [InlineData(HttpStatusCode.Forbidden, FetchOutcomeType.RobotsDisallowed, false)]
    [InlineData(HttpStatusCode.InternalServerError, FetchOutcomeType.HttpError, false)]
    [InlineData(HttpStatusCode.TooManyRequests, FetchOutcomeType.RateLimited, false)]
    public async Task Robots_ShouldHoldTheHostBack_ForTheWaitTheirAnswerNames(
        HttpStatusCode status,
        FetchOutcomeType expected,
        bool isDeferred)
    {
        var host = new FetchTestHost();
        Answer(host, "/robots.txt", status, Long);

        var first = await host.Fetcher.FetchAsync(Request(paced: false, robots: true));
        var pausedUntil = host.Hosts.State.PausedUntil;
        DateTimeOffset? asked = host.Clock.Now + Long;
        host.Clock.Now += Long - TimeSpan.FromSeconds(1);
        await host.Fetcher.FetchAsync(Request(paced: false, robots: true));
        int early = host.Transport.Requests.Count;
        host.Clock.Now += TimeSpan.FromSeconds(1);
        await host.Fetcher.FetchAsync(Request(paced: false, robots: true));

        first.OutcomeType.Should().Be(expected);
        first.IsDeferred.Should().Be(isDeferred, "a page kept back by its robots answer was not asked for");
        if (expected != FetchOutcomeType.RobotsDisallowed)
            first.RetryAfter.Should().Be(Long);
        pausedUntil.Should().Be(isDeferred ? null : asked, "a refusal's pause lasts as long as the wait it names");
        early.Should().Be(1, "nothing is sent before the wait ends");
        host.Transport.Requests.Should().HaveCountGreaterThan(1, "the host is asked again once it ends");
    }

    [Theory]
    [InlineData("7200", false)]
    [InlineData("7200", true)]
    [InlineData("Tue, 27 Oct 2026 12:00:00 GMT", false)]
    [InlineData("Tue, 27 Oct 2026 12:00:00 GMT", true)]
    public async Task Page_ShouldBeAskedForAgain_OnlyOnceTheWaitItsRefusalNamesHasEnded(string wait, bool paced)
    {
        var host = new FetchTestHost();
        var refusal = FetchTestHost.Response(HttpStatusCode.TooManyRequests);
        refusal.Headers.TryAddWithoutValidation("Retry-After", wait).Should().BeTrue();
        host.Transport.Responses.Enqueue(refusal);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "event"));
        var until = host.Clock.Now + Long;

        var refused = await host.Fetcher.FetchAsync(Request(paced, robots: false));
        host.Clock.Now = until - TimeSpan.FromSeconds(1);
        var early = await host.Fetcher.FetchAsync(Request(paced, robots: false));
        int sent = host.Transport.Requests.Count;
        host.Clock.Now = until;
        var read = await host.Fetcher.FetchAsync(Request(paced, robots: false));

        (refused.OutcomeType, refused.RetryAfter).Should().Be((FetchOutcomeType.RateLimited, Long));
        (early.OutcomeType, early.RetryAfter).Should().Be((FetchOutcomeType.RateLimited, TimeSpan.FromSeconds(1)));
        sent.Should().Be(1, "nothing is sent before the wait ends");
        read.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Hosts.State.ConsecutiveFailures.Should().Be(0);
    }

    [Theory]
    [InlineData(false, HttpStatusCode.TooManyRequests, false, FetchOutcomeType.RateLimited)]
    [InlineData(false, HttpStatusCode.TooManyRequests, true, FetchOutcomeType.RateLimited)]
    [InlineData(true, HttpStatusCode.TooManyRequests, false, FetchOutcomeType.RateLimited)]
    [InlineData(true, HttpStatusCode.TooManyRequests, true, FetchOutcomeType.RateLimited)]
    [InlineData(false, HttpStatusCode.InternalServerError, false, FetchOutcomeType.HttpError)]
    [InlineData(true, HttpStatusCode.BadGateway, false, FetchOutcomeType.HttpError)]
    public async Task Refusal_ShouldKeepItsWait_WhenItsBodyIsTooLargeOrCutOff(
        bool robots,
        HttpStatusCode status,
        bool isReset,
        FetchOutcomeType expected)
    {
        var host = new FetchTestHost { Options = { MaximumResponseBytes = 64 } };
        var refusal = FetchTestHost.Response(status, new string('a', 65));
        if (isReset)
            refusal.Content = new StreamContent(new ResetStream());
        refusal.Headers.RetryAfter = new(Long);
        host.Transport.Responses.Enqueue(refusal);
        DateTimeOffset asked = host.Clock.Now + Long;

        var first = await host.Fetcher.FetchAsync(Request(paced: false, robots));
        host.Clock.Now += TimeSpan.FromMinutes(6);
        await host.Fetcher.FetchAsync(Request(paced: false, robots));

        first.OutcomeType.Should().Be(expected);
        host.Hosts.State.PausedUntil.Should().Be(asked);
        host.Transport.Requests.Should().ContainSingle("nothing is sent before the wait ends");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Redirect_ShouldHoldTheHostBack_ForALongerWaitThanAFetchMayTake(bool paced)
    {
        var host = new FetchTestHost();
        Answer(host, "/event", HttpStatusCode.Redirect, Long);

        var result = await host.Fetcher.FetchAsync(Request(paced, robots: false));

        result.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        result.RetryAfter.Should().Be(Long);
        host.Hosts.State.RetryAfterUntil.Should().Be(host.Clock.Now + Long);
        host.Transport.Requests.Select(request => request.Uri.AbsolutePath).Should().Equal("/event");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ShortWait_ShouldBeSatOut_BeforeTheNextRequest(bool paced, bool robots)
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        var started = host.Clock.Now;
        Answer(host, robots ? "/robots.txt" : "/event", HttpStatusCode.Redirect, TimeSpan.FromSeconds(10));
        var starts = new List<TimeSpan>();
        var answer = host.Transport.SendOverride!;
        host.Transport.SendOverride = (request, cancellation) =>
        {
            starts.Add(host.Clock.Now - started);
            return answer(request, cancellation);
        };

        var result = await host.Fetcher.FetchAsync(Request(paced, robots));

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        starts.Take(2).Should().Equal(TimeSpan.Zero, TimeSpan.FromSeconds(10));
        host.Hosts.State.RetryAfterUntil.Should().BeNull("a wait the fetch sat out pauses nobody");
    }

    /// <summary>Answers one path with the status and the wait, and every other path as allowed.</summary>
    private static void Answer(
        FetchTestHost host,
        string path,
        HttpStatusCode status,
        TimeSpan wait)
    {
        host.Transport.SendOverride = (request, _) =>
        {
            bool isNamed = request.RequestUri!.AbsolutePath == path;
            var reply = FetchTestHost.Response(isNamed ? status : HttpStatusCode.OK, "User-agent: *\nAllow: /", "text/plain");
            if (isNamed)
                reply.Headers.RetryAfter = new(wait);
            if (isNamed && (int)status is 301 or 302)
                reply.Headers.Location = new Uri("/moved", UriKind.Relative);

            return Task.FromResult(reply);
        };
    }

    private static FetchRequest Request(bool paced, bool robots)
    {
        return new()
        {
            Uri = new Uri("https://example.com/event"), Pace = paced ? new RequestPace() : null,
            RobotsPolicyType = robots ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore,
        };
    }

    /// <summary>A body whose connection is reset on the first read.</summary>
    private sealed class ResetStream : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            throw new IOException("Connection reset.");
        }
    }
}
