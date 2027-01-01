using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Http.Safety;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Fetching;

/// <summary>Sends requests through the fetch handler itself, as a step's raw HTTP client does.</summary>
public sealed class SourceFetchHandlerTests
{
    private static readonly Uri Page = new("https://example.com/event");

    [Theory]
    [InlineData("POST", "https://example.com/event")]
    [InlineData("GET", "ftp://example.com/event")]
    [InlineData("GET", "https://user:password@example.com/event")]
    public async Task Send_ShouldRefuseWithoutTouchingTheHost_WhenTheRequestIsNoPublicPageRead(string method, string url)
    {
        var host = new FetchTestHost();

        var (reply, said) = await SendAsync(host, new HttpRequestMessage(new HttpMethod(method), url));

        reply.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        said!.OutcomeType.Should().Be(FetchOutcomeType.InvalidRedirect);
        host.Hosts.Acquisitions.Should().Be(0);
        host.Transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Send_ShouldObeyRobots_WhenTheRequestCarriesNoPolicyOfItsOwn()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nDisallow: /", type: "text/plain"));

        var (reply, said) = await SendAsync(host, new HttpRequestMessage(HttpMethod.Get, Page));

        reply.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        said!.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        host.Transport.Requests.Should().ContainSingle().Which.Uri.AbsolutePath.Should().Be("/robots.txt");
    }

    [Fact]
    public async Task Send_ShouldKeepTheCallersHeaders_ExceptThoseTheRouteOwns()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response());
        var message = Unobeyed(HttpMethod.Get);
        foreach (var (name, value) in new[] { ("User-Agent", "Else/1"), ("Cookie", "own=1"), ("Host", "other.example"), ("Accept-Encoding", "zstd"), ("X-Trace", "a") })
            message.Headers.TryAddWithoutValidation(name, value);

        await SendAsync(host, message);

        var sent = host.Transport.Requests.Should().ContainSingle().Which.Headers;
        sent["User-Agent"].Should().Be(host.Options.UserAgent);
        sent["Accept-Encoding"].Should().Be("gzip, br");
        sent["X-Trace"].Should().Be("a");
        sent.Should().NotContainKeys("Cookie", "Host");
    }

    [Fact]
    public async Task Send_ShouldReadNoBodyAndKeepItsLength_WhenItAsksForTheHeadOfALargePage()
    {
        var host = new FetchTestHost();
        host.Options.MaximumResponseBytes = 10;
        var head = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) };
        head.Content.Headers.ContentLength = 5000;
        head.Content.Headers.ContentEncoding.Add("deflate");
        host.Transport.Responses.Enqueue(head);

        var (reply, said) = await SendAsync(host, Unobeyed(HttpMethod.Head));

        said!.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        reply.Content.Headers.ContentLength.Should().Be(5000);
        host.Hosts.State.PausedUntil.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fetch_ShouldRefuseWithoutPausingTheHost_WhenItsAddressIsNotPublic(bool paced)
    {
        var host = new FetchTestHost();
        host.Transport.SendOverride = (_, _) => throw new HttpRequestException("connect", new OutboundAddressBlockedException("example.com"));

        var result = await host.Fetcher.FetchAsync(Request() with { Pace = paced ? new RequestPace() : null });

        (result.OutcomeType, result.Message).Should().Be((FetchOutcomeType.InvalidRedirect, "Destination failed the public-network policy."));
        (host.Hosts.State.PausedUntil, host.Hosts.State.ConsecutiveFailures).Should().Be(((DateTimeOffset?)null, 0));
        host.Hosts.Disposals.Should().Be(host.Hosts.Acquisitions);
    }

    [Fact]
    public async Task Fetch_ShouldFailAsTooLarge_WhenA304StandsForAKeptBodyPastTheLimit()
    {
        var host = new FetchTestHost();
        var first = FetchTestHost.Response(body: "a page of some length");
        first.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
        host.Transport.Responses.Enqueue(first);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.NotModified, string.Empty));
        await host.Fetcher.FetchAsync(Request());
        host.Options.MaximumResponseBytes = 5;

        var result = await host.Fetcher.FetchAsync(Request());

        result.OutcomeType.Should().Be(FetchOutcomeType.ResponseTooLarge);
        host.Hosts.State.PauseReason.Should().Be(nameof(FetchOutcomeType.ResponseTooLarge));
        host.Hosts.State.PausedUntil.Should().Be(host.Clock.Now + host.Options.RefusalBackoff);
    }

    [Theory]
    [InlineData(20, 20, null)]
    [InlineData(600, 0, 600)]
    public async Task Fetch_ShouldHoldTheHostBackForTheNamedWait_WhenAPageIsOnlyAGate(
        int asked,
        int next,
        int? retry)
    {
        var host = new FetchTestHost();
        var gate = FetchTestHost.Response(body: "<p>Confirm your age.</p><button>Yes</button>");
        gate.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(asked));
        host.Transport.Responses.Enqueue(gate);

        var result = await host.Fetcher.FetchAsync(Request());

        (result.OutcomeType, result.RetryAfter).Should().Be((FetchOutcomeType.UnexpectedContent, TimeSpan.FromSeconds(asked)));
        var state = host.Hosts.State;
        state.PausedUntil.Should().BeNull("a gate stops its page, not the host");
        state.NextAllowedAt.Should().Be(host.Clock.Now.AddSeconds(next));
        state.RetryAfterUntil.Should().Be(retry is { } wait ? host.Clock.Now.AddSeconds(wait) : null);
    }

    [Fact]
    public async Task Fetch_ShouldAnswerWithItsOwnStop_WhenABudgetEndsAtTheRedirectToASignInPage()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(new HttpResponseMessage(HttpStatusCode.Redirect) { Headers = { Location = new Uri("/login", UriKind.Relative) } });

        var result = await host.Fetcher.FetchAsync(Request() with { MaxRequests = 1 });

        (result.OutcomeType, result.IsDeferred).Should().Be((FetchOutcomeType.FetchTimeout, true));
        host.Hosts.State.PausedUntil.Should().BeNull("only a page the rules close proves the wall");
    }

    [Fact]
    public async Task Fetch_ShouldNameAtLeastTheMinimumWait_WhenTheHostsLockTookTheStartWaitAndItsTurnIsDue()
    {
        var host = new FetchTestHost();
        host.Options.MinimumDelay = TimeSpan.FromSeconds(5);
        host.Hosts.OnAcquired = () => host.Clock.Now += host.Options.MaximumStartWait;

        var result = await host.Fetcher.FetchAsync(Request());

        (result.OutcomeType, result.IsDeferred, result.RetryAfter).Should().Be((FetchOutcomeType.FetchTimeout, true, host.Options.MinimumDelay));
        host.Transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Fetch_ShouldGiveTheLockBackOnce_WhenTheSaveBeforeAPacedRequestFails()
    {
        var host = new FetchTestHost();
        int saves = 0;
        host.Hosts.OnSaving = () =>
        {
            if (++saves == 2)
                throw new InvalidOperationException("The store is gone.");
        };

        var fetching = () => host.Fetcher.FetchAsync(Request() with { Pace = new RequestPace() });

        await fetching.Should().ThrowAsync<InvalidOperationException>().WithMessage("The store is gone.");
        (saves, host.Hosts.Acquisitions, host.Hosts.Disposals).Should().Be((2, 1, 1));
        host.Transport.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Fetch_ShouldKeepTheRoutesCookies_AndIgnoreAMalformedOne()
    {
        var host = new FetchTestHost();
        var first = FetchTestHost.Response();
        first.Headers.TryAddWithoutValidation("Set-Cookie", ["=bad;;=", "city=tashkent; path=/"]);
        host.Transport.Responses.Enqueue(first);
        host.Transport.Responses.Enqueue(FetchTestHost.Response());
        var request = Request() with { Cookies = new CookieContainer() };

        (await host.Fetcher.FetchAsync(request)).OutcomeType.Should().Be(FetchOutcomeType.Ok);
        await host.Fetcher.FetchAsync(request);

        host.Transport.Requests[0].Headers.Should().NotContainKey("Cookie");
        host.Transport.Requests[1].Headers["Cookie"].Should().Be("city=tashkent");
    }

    [Theory]
    [InlineData("Accept-Encoding", true)]
    [InlineData("Cookie", false)]
    public async Task Fetch_ShouldKeepValidatorsOnly_WhenThePageVariesByNothingButItsEncoding(string vary, bool isKept)
    {
        var host = new FetchTestHost();
        var first = FetchTestHost.Response();
        first.Content.Headers.LastModified = host.Clock.Now.AddDays(-1);
        first.Headers.Vary.Add(vary);
        host.Transport.Responses.Enqueue(first);
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        await host.Fetcher.FetchAsync(Request());
        await host.Fetcher.FetchAsync(Request());

        host.Transport.Requests[1].Headers.ContainsKey("If-Modified-Since").Should().Be(isKept);
    }

    [Fact]
    public async Task Fetch_ShouldReadRobotsAsUtf8_WhenTheirCharsetIsUnknown()
    {
        var host = new FetchTestHost();
        var robots = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes("User-agent: *\nDisallow: /event")) };
        robots.Content.Headers.TryAddWithoutValidation("Content-Type", "text/plain; charset=nonsense");
        host.Transport.Responses.Enqueue(robots);

        var result = await host.Fetcher.FetchAsync(Request() with { RobotsPolicyType = RobotsPolicyType.Obey });

        result.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
    }

    [Fact]
    public async Task Fetch_ShouldDrainTheWire_WhenADecoderLeavesMoreThanItsOwnBuffer()
    {
        byte[] page = Encoding.UTF8.GetBytes("content"), rest = new byte[40_000];
        using var encoded = new MemoryStream();
        await using (var brotli = new System.IO.Compression.BrotliStream(encoded, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            await brotli.WriteAsync(page);
        byte[] wire = [.. encoded.ToArray(), .. rest];
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Encoded(wire, "br"));

        var result = await host.Fetcher.FetchAsync(Request());

        result.Document!.Body.ToArray().Should().Equal(page);
        result.ResourceUsage.Bytes.Should().Be(wire.Length);
    }

    private static FetchRequest Request()
    {
        return new() { Uri = Page, RobotsPolicyType = RobotsPolicyType.Ignore };
    }

    private static HttpRequestMessage Unobeyed(HttpMethod method)
    {
        var message = new HttpRequestMessage(method, Page);
        message.Options.Set(SourceFetchMetadata.RequestKey, Request());

        return message;
    }

    private static async Task<(HttpResponseMessage Reply, SourceFetchMetadata? Said)> SendAsync(FetchTestHost host, HttpRequestMessage message)
    {
        var clock = new UtcClock(host.Clock);
        using var client = new HttpClient(new SourceFetchHandler(new OpenRoutes(host.Transport), host.Hosts, host.Options, new GenericChallengeDetector(clock), clock, host.Clock));
        var reply = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead);
        message.Options.TryGetValue(SourceFetchMetadata.ResponseKey, out var said);

        return (reply, said);
    }

    /// <summary>Gives each fetch a shared route to every address over the scripted transport.</summary>
    private sealed class OpenRoutes(HttpMessageHandler transport) : IFetchTransportFactory
    {
        public ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IFetchTransportLease>(
                new Lease(new HttpClient(transport, disposeHandler: false)));
        }

        private sealed class Lease(HttpClient client) : IFetchTransportLease
        {
            public HttpClient Client => client;
            public CookieContainer? Cookies => null;
            public bool IsPrivate => false;
            public string RouteKey => "open";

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
}
