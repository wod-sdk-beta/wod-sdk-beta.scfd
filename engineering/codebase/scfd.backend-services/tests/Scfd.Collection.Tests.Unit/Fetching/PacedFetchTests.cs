using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Pins pacing: a paced request reserves its start under the host lock and sends outside it.</summary>
public sealed class PacedFetchTests
{
    private static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(250);

    [Fact]
    public async Task Paced_ShouldReserveItsOwnGapBelowTheHostMinimumTheHostPaceAndTheReadersGap()
    {
        var host = Create();
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        var result = await host.Fetcher.FetchAsync(Request(Gap) with { MinDelay = TimeSpan.FromSeconds(3) });

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.ResourceUsage.Requests.Should().Be(1);
        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(Gap);
    }

    [Fact]
    public async Task Unpaced_ShouldKeepTheLongestOfTheHostMinimumThePaceAndTheReadersGap()
    {
        var host = Create();
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        await host.Fetcher.FetchAsync(Request(pace: null) with { MinDelay = TimeSpan.FromSeconds(3) });

        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(TimeSpan.FromSeconds(3));
        host.Hosts.Acquisitions.Should().Be(1);
    }

    [Fact]
    public async Task Paced_ShouldFallBackToTheHostGap_WhenThePipelineSetsNoGapOfItsOwn()
    {
        var host = Create();
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        await host.Fetcher.FetchAsync(Request(pace: new RequestPace()) with { MinDelay = TimeSpan.FromSeconds(3) });

        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task Paced_ShouldRaiseItsGapToARobotsCrawlDelay()
    {
        var host = Create();
        CacheRobots(host, "User-agent: *\nCrawl-delay: 5\nAllow: /");
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        var result = await host.Fetcher.FetchAsync(Request(Gap) with { RobotsPolicyType = RobotsPolicyType.Obey });

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(TimeSpan.FromSeconds(5));
        host.Hosts.State.CrawlDelaySeconds.Should().Be(5);
        host.Transport.Requests.Select(item => item.Uri.AbsolutePath).Should().Equal("/event");
    }

    [Fact]
    public async Task Paced_ShouldNotSend_WhenRobotsDisallowThePath()
    {
        var host = Create();
        CacheRobots(host, "User-agent: *\nDisallow: /event");
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        var result = await host.Fetcher.FetchAsync(Request(Gap) with { RobotsPolicyType = RobotsPolicyType.Obey });

        result.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        host.Transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Unpaced_ShouldRaiseItsFirstGapToARobotsCrawlDelay()
    {
        var host = Create();
        CacheRobots(host, "User-agent: *\nCrawl-delay: 5\nAllow: /");
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        await host.Fetcher.FetchAsync(Request() with { RobotsPolicyType = RobotsPolicyType.Obey });

        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Unpaced_ShouldKeepTheHostsOwnMinimum_WhenItIsTheLongestGap()
    {
        var host = Create();
        host.Hosts.State.MinimumDelayMilliseconds = 7000;
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        await host.Fetcher.FetchAsync(Request());

        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(TimeSpan.FromSeconds(7));
    }

    [Theory]
    [InlineData(8000, 8000)]
    [InlineData(2000, 250)]
    [InlineData(1000, 250)]
    public async Task Paced_ShouldFollowADelayARefusalRaised_ButNotTheRestingOne(int adaptiveMs, int expectedMs)
    {
        var host = Create();
        host.Hosts.State.AdaptiveDelayMilliseconds = adaptiveMs;
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        await host.Fetcher.FetchAsync(Request(Gap));

        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(TimeSpan.FromMilliseconds(expectedMs));
    }

    [Fact]
    public async Task Paced_ShouldStartTwoRequestsOneGapApartAndOverlapThemInFlight()
    {
        var host = Create();
        host.Clock.IsSkippingWaits = true;
        var starts = new List<DateTimeOffset>();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Transport.SendOverride = async (_, cancellation) =>
        {
            int index;

            lock (starts)
            {
                starts.Add(host.Clock.Now);
                index = starts.Count;
            }

            // The first reply waits for the second request to start: with the lock held through a request, this never ends.
            if (index == 1)
            {
                firstStarted.TrySetResult();
                await secondStarted.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            }
            else
                secondStarted.TrySetResult();

            return FetchTestHost.Response();
        };

        var first = host.Fetcher.FetchAsync(Request(Gap));
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var second = host.Fetcher.FetchAsync(Request(Gap));
        var answers = await Task.WhenAll(first, second);

        answers.Should().OnlyContain(answer => answer.OutcomeType == FetchOutcomeType.Ok);
        starts.Should().HaveCount(2);
        (starts[1] - starts[0]).Should().Be(Gap, "the second start waits for the first request's reserved gap");
        host.Hosts.Disposals.Should().Be(host.Hosts.Acquisitions);
    }

    [Fact]
    public async Task Paced_ShouldNotClearAPauseThatARefusalSetAfterItsStart()
    {
        var host = Create();
        var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Hosts.State.ConsecutiveFailures = 2;
        host.Hosts.State.PauseReason = nameof(FetchOutcomeType.HttpError);
        host.Hosts.State.PausedUntil = host.Clock.Now.AddMinutes(-1);
        host.Transport.SendOverride = async (_, cancellation) =>
        {
            sent.TrySetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            return FetchTestHost.Response();
        };

        var request = host.Fetcher.FetchAsync(Request(Gap));
        await sent.Task.WaitAsync(TimeSpan.FromSeconds(10));
        // A sibling's refusal lands while this reply is in flight.
        host.Hosts.State.ConsecutiveFailures = 1;
        host.Hosts.State.PauseReason = nameof(FetchOutcomeType.RateLimited);
        host.Hosts.State.PausedUntil = host.Clock.Now.AddMinutes(15);
        host.Hosts.State.RetryAfterUntil = host.Clock.Now.AddMinutes(20);
        release.SetResult();
        var result = await request;

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Hosts.State.PausedUntil.Should().Be(host.Clock.Now.AddMinutes(15));
        host.Hosts.State.PauseReason.Should().Be(nameof(FetchOutcomeType.RateLimited));
        host.Hosts.State.ConsecutiveFailures.Should().Be(1);
        host.Hosts.State.RetryAfterUntil.Should().Be(host.Clock.Now.AddMinutes(20));
    }

    [Fact]
    public async Task Paced_ShouldKeepTheLongerRetryAfter_WhenASiblingAsksForLess()
    {
        var host = Create();
        var secondSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int sent = 0;
        host.Transport.SendOverride = async (_, cancellation) =>
        {
            bool isFirst = Interlocked.Increment(ref sent) == 1;
            if (isFirst)
                await secondSent.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            else
            {
                secondSent.TrySetResult();
                await release.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            }

            var reply = FetchTestHost.Response(HttpStatusCode.TooManyRequests);
            reply.Headers.RetryAfter = new RetryConditionHeaderValue(isFirst ? TimeSpan.FromHours(6) : TimeSpan.FromSeconds(30));
            return reply;
        };

        var first = host.Fetcher.FetchAsync(Request(Gap));
        await UntilReleasedAsync(host);
        var second = host.Fetcher.FetchAsync(Request(Gap));
        await first;
        release.SetResult();
        (await second).OutcomeType.Should().Be(FetchOutcomeType.RateLimited);

        host.Hosts.State.PausedUntil.Should().Be(host.Clock.Now.AddHours(6));
        host.Hosts.State.RetryAfterUntil.Should().Be(host.Clock.Now.AddHours(6));
    }

    [Theory]
    [InlineData(6 * 3600, FetchOutcomeType.RateLimited)]
    [InlineData(1, FetchOutcomeType.HttpError)]
    public async Task Paced_ShouldNameThePauseByTheRefusalThatLastsLongest(int retryAfterSeconds, FetchOutcomeType expected)
    {
        var host = Create();
        var secondSent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int sent = 0;
        host.Transport.SendOverride = async (_, cancellation) =>
        {
            if (Interlocked.Increment(ref sent) == 1)
            {
                await secondSent.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
                var limited = FetchTestHost.Response(HttpStatusCode.TooManyRequests);
                limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(retryAfterSeconds));
                return limited;
            }

            secondSent.TrySetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            return FetchTestHost.Response(HttpStatusCode.InternalServerError);
        };

        var first = host.Fetcher.FetchAsync(Request(Gap));
        await UntilReleasedAsync(host);
        var second = host.Fetcher.FetchAsync(Request(Gap));
        await first;
        release.SetResult();
        await second;

        (await host.Fetcher.FetchAsync(Request(Gap))).OutcomeType.Should().Be(expected);
        host.Hosts.State.PauseReason.Should().Be(expected.ToString());
    }

    [Fact]
    public async Task Paced_ShouldReadARateLimit_WhenTheStoredPauseReasonCombinesNames()
    {
        var host = Create();
        host.Hosts.State.PauseReason = "HttpError,Challenge";
        host.Hosts.State.PausedUntil = host.Clock.Now.AddMinutes(5);

        var result = await host.Fetcher.FetchAsync(Request(Gap));

        result.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
    }

    [Fact]
    public async Task Paced_ShouldClearAPauseThatEndedBeforeItsStart_AndSetRetryAfter()
    {
        var host = Create();
        host.Hosts.State.ConsecutiveFailures = 2;
        host.Hosts.State.PauseReason = nameof(FetchOutcomeType.HttpError);
        host.Hosts.State.PausedUntil = host.Clock.Now.AddMinutes(-1);
        host.Hosts.State.AdaptiveDelayMilliseconds = 10_000;
        var reply = FetchTestHost.Response();
        reply.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
        host.Transport.Responses.Enqueue(reply);

        var result = await host.Fetcher.FetchAsync(Request(Gap));

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Hosts.State.PausedUntil.Should().BeNull();
        host.Hosts.State.PauseReason.Should().BeNull();
        host.Hosts.State.ConsecutiveFailures.Should().Be(0);
        host.Hosts.State.RetryAfterUntil.Should().Be(host.Clock.Now.AddSeconds(30));
        host.Hosts.State.AdaptiveDelayMilliseconds.Should().Be(9000, "a reply decays the raised delay by a tenth");
        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(TimeSpan.FromSeconds(10), "the raised delay spaced the start that was reserved before the reply");
    }

    [Theory]
    [InlineData("http500", FetchOutcomeType.HttpError)]
    [InlineData("network", FetchOutcomeType.NetworkError)]
    [InlineData("oversize", FetchOutcomeType.ResponseTooLarge)]
    public async Task Paced_ShouldPauseTheHost_WhenTheReplyFailsAsItDoesUnpaced(string scenario, FetchOutcomeType expected)
    {
        foreach (bool paced in new[] { true, false })
        {
            var host = Create();
            switch (scenario)
            {
                case "http500": host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.InternalServerError)); break;
                case "network": host.Transport.SendOverride = (_, _) => Task.FromException<HttpResponseMessage>(new HttpRequestException("failed")); break;
                default:
                    host.Options.MaximumResponseBytes = 1;
                    host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "content"));
                    break;
            }

            var result = await host.Fetcher.FetchAsync(Request(paced ? Gap : null));

            result.OutcomeType.Should().Be(expected, paced ? "paced" : "unpaced");
            host.Hosts.State.PausedUntil.Should().NotBeNull(paced ? "paced" : "unpaced");
            host.Hosts.State.PauseReason.Should().Be(expected.ToString());
            host.Hosts.State.ConsecutiveFailures.Should().Be(1);
            host.Hosts.State.AdaptiveDelayMilliseconds.Should().BeGreaterThan(0);
            host.Hosts.Disposals.Should().Be(host.Hosts.Acquisitions);
        }
    }

    [Fact]
    public async Task Paced_ShouldRefuseWithoutSendingAnything_WhileTheHostIsPaused()
    {
        var host = Create();
        host.Hosts.State.PausedUntil = host.Clock.Now.AddMinutes(5);
        host.Hosts.State.PauseReason = nameof(FetchOutcomeType.RateLimited);

        var result = await host.Fetcher.FetchAsync(Request(Gap));

        result.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        result.RetryAfter.Should().Be(TimeSpan.FromMinutes(5));
        host.Transport.Requests.Should().BeEmpty();
        host.Hosts.Disposals.Should().Be(1);
    }

    [Theory]
    [InlineData(nameof(FetchOutcomeType.RateLimited), true)]
    [InlineData(nameof(FetchOutcomeType.Blocked), true)]
    [InlineData(nameof(FetchOutcomeType.RateLimited), false)]
    public async Task Paced_ShouldNotSend_WhenASiblingsRefusalPausedTheHostWhileItWaitedForItsReservedStart(string reason, bool pausedUntil)
    {
        var host = Create();
        // A sibling's reservation puts this request's start 400 ms ahead.
        host.Hosts.State.NextAllowedAt = host.Clock.Now.AddMilliseconds(400);
        host.Transport.Responses.Enqueue(FetchTestHost.Response());
        host.Clock.IsSkippingWaits = true;
        host.Clock.OnWait = () =>
        {
            host.Hosts.State.PauseReason = reason;
            if (pausedUntil)
                host.Hosts.State.PausedUntil = host.Clock.Now.AddMinutes(5);
            else
                host.Hosts.State.RetryAfterUntil = host.Clock.Now.AddMinutes(5);
        };

        var result = await host.Fetcher.FetchAsync(Request(Gap));

        result.OutcomeType.Should().Be(Enum.Parse<FetchOutcomeType>(reason));
        result.RetryAfter.Should().Be(TimeSpan.FromMinutes(5));
        result.ResourceUsage.Requests.Should().Be(0, "a request the pause stopped sends nothing");
        host.Transport.Requests.Should().BeEmpty("the pause is checked again before the request goes out");
        host.Hosts.Disposals.Should().Be(host.Hosts.Acquisitions);
    }

    [Fact]
    public async Task Paced_ShouldSendAfterItsWait_WhenNothingPausedTheHostMeanwhile()
    {
        var host = Create();
        host.Hosts.State.NextAllowedAt = host.Clock.Now.AddMilliseconds(100);
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        var result = await host.Fetcher.FetchAsync(Request(Gap));

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Transport.Requests.Should().ContainSingle();
        host.Hosts.Acquisitions.Should().Be(3, "a reservation, the check after the wait and the record of the reply");
        host.Hosts.Disposals.Should().Be(3);
    }

    [Fact]
    public async Task Paced_ShouldTakeAShortLeasePerHopAndRecordItsResult_WhenRobotsAndARedirectAreInvolved()
    {
        var host = Create();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
        var redirect = FetchTestHost.Response(HttpStatusCode.Redirect);
        redirect.Headers.Location = new Uri("/final", UriKind.Relative);
        host.Transport.Responses.Enqueue(redirect);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "final"));

        var result = await host.Fetcher.FetchAsync(Request(Gap) with { RobotsPolicyType = RobotsPolicyType.Obey });

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Document!.FinalUrl.AbsolutePath.Should().Be("/final");
        host.Transport.Requests.Select(item => item.Uri.AbsolutePath).Should().Equal("/robots.txt", "/event", "/final");
        host.Hosts.Acquisitions.Should().Be(5, "a reservation and a pause check after the wait for each of the two hops, and one lease to record the reply");
        host.Hosts.Disposals.Should().Be(5);
    }

    [Fact]
    public async Task Paced_ShouldReplayTheCachedBodyOfA304()
    {
        var host = Create();
        var ten = TimeSpan.FromMilliseconds(10);
        var first = FetchTestHost.Response(body: "cached-body");
        first.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
        host.Transport.Responses.Enqueue(first);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.NotModified, string.Empty));

        await host.Fetcher.FetchAsync(Request(ten));
        var second = await host.Fetcher.FetchAsync(Request(ten));

        second.IsNotModified.Should().BeTrue();
        System.Text.Encoding.UTF8.GetString(second.Document!.Body.Span).Should().Be("cached-body");
        host.Transport.Requests[1].Headers["If-None-Match"].Should().Be("\"v1\"");
    }

    [Fact]
    public async Task Paced_ShouldNeverMoveTheNextAllowedTimeBackward()
    {
        var host = Create();
        var far = host.Clock.Now.AddMinutes(10);
        host.Transport.Responses.Enqueue(FetchTestHost.Response());
        host.Transport.SendOverride = (_, _) =>
        {
            // Another pipeline reserved a start far ahead while this request was in flight.
            host.Hosts.State.NextAllowedAt = far;
            return Task.FromResult(FetchTestHost.Response());
        };

        await host.Fetcher.FetchAsync(Request(Gap));

        host.Hosts.State.NextAllowedAt.Should().Be(far);
    }

    /// <summary>Waits for the first request to release the host's lock, failing after ten seconds.</summary>
    private static async Task UntilReleasedAsync(FetchTestHost host)
    {
        var waited = Stopwatch.StartNew();

        while (host.Hosts.Disposals < 1)
        {
            waited.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(10), "the first request releases the host's lock");
            await Task.Delay(5);
        }
    }

    private static FetchTestHost Create()
    {
        var host = new FetchTestHost();
        host.Options.MinimumDelay = TimeSpan.FromSeconds(2);
        host.Hosts.State.MinimumDelayMilliseconds = 2000;
        host.Hosts.State.AdaptiveDelayMilliseconds = 2000;
        return host;
    }

    /// <summary>Caches a robots reply for the request's origin, so the fetch reads no <c>robots.txt</c>.</summary>
    private static void CacheRobots(FetchTestHost host, string body)
    {
        host.Hosts.State.Robots["https://example.com"] = new RobotsAnswer(200, body, host.Clock.Now, null, 0);
    }

    private static FetchRequest Request(TimeSpan? gap = null, RequestPace? pace = null)
    {
        return new()
        {
            Uri = new Uri("https://example.com/event"), RobotsPolicyType = RobotsPolicyType.Ignore,
            Pace = pace ?? (gap is { } own ? new RequestPace { Gap = own } : null),
        };
    }
}
