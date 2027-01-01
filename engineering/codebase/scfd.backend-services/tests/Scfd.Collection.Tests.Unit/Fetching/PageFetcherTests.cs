using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Collection.Tests.Unit.Fetching;

public sealed class PageFetcherTests
{
    [Fact]
    public async Task Fetch_ShouldKeepTheGuardAndUseANoDrainClientOnlyForOptedInRequests()
    {
        var services = new ServiceCollection();
        services.AddSourceCollection();
        using var provider = services.BuildServiceProvider();
        var transports = provider.GetRequiredService<IFetchTransportFactory>();
        var address = new Uri("https://example.com/catalog");
        await using var full = await transports.AcquireAsync(address);
        await using var prefix = await transports.AcquireAsync(address, runCookies: null, allowPrefix: true, cancellationToken: default);

        full.CanStopBodyEarly.Should().BeFalse();
        prefix.CanStopBodyEarly.Should().BeTrue();

        var handlers = provider.GetRequiredService<IHttpMessageHandlerFactory>();
        HttpMessageHandler prefixHandler = handlers.CreateHandler(SourceFetchClientNames.DirectPrefix);
        HttpMessageHandler fullHandler = handlers.CreateHandler(SourceFetchClientNames.Direct);
        SocketsTransport(prefixHandler).MaxResponseDrainSize.Should().Be(0);
        SocketsTransport(fullHandler).MaxResponseDrainSize.Should().BeGreaterThan(0);

        // The guarded client refuses a disallowed destination without opening a socket.
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1/private");
        await Assert.ThrowsAnyAsync<HttpRequestException>(async () => await prefix.Client.SendAsync(request));

        static SocketsHttpHandler SocketsTransport(HttpMessageHandler handler)
        {
            while (handler is DelegatingHandler { InnerHandler: { } inner })
                handler = inner;

            return Assert.IsType<SocketsHttpHandler>(handler);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fetch_ShouldUseTheFullResponseOnFallback_AndNeverCacheAnEarlyPrefix(bool paced)
    {
        var host = new FetchTestHost { CanStopBodyEarly = true };
        string tail = new string('b', 90000);
        var catalog = FetchTestHost.Response(body: new string('a', 70000) + "catalog-end" + tail);
        catalog.Headers.ETag = new EntityTagHeaderValue("\"prefix-v1\"");
        host.Transport.Responses.Enqueue(catalog);
        var fallback = FetchTestHost.Response(body: tail);
        fallback.Headers.ETag = new EntityTagHeaderValue("\"whole-v2\"");
        host.Transport.Responses.Enqueue(fallback);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.NotModified, string.Empty));
        var request = new FetchRequest
        {
            Uri = new Uri("https://example.com/catalog"),
            RobotsPolicyType = RobotsPolicyType.Ignore,
            HtmlPrefixPolicy = new MarkerPrefixPolicy(),
            Pace = paced ? new RequestPace { Gap = TimeSpan.Zero } : null,
        };

        var prefix = await host.Fetcher.FetchAsync(request);

        prefix.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        prefix.Document!.IsBodyPrefix.Should().BeTrue();
        prefix.ResourceUsage.Bytes.Should().BeLessThan(160011);
        prefix.Document.Headers.Should().NotContain(header => header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
            && header.Value != prefix.Document.Body.Length.ToString());

        var whole = await host.Fetcher.FetchAsync(request);

        whole.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        whole.Document!.IsBodyPrefix.Should().BeFalse();
        whole.ResourceUsage.Bytes.Should().Be(tail.Length);
        host.Transport.Requests[1].Headers.Should().NotContainKey("If-None-Match");

        var unchanged = await host.Fetcher.FetchAsync(request);

        unchanged.IsNotModified.Should().BeTrue();
        unchanged.Document!.IsBodyPrefix.Should().BeFalse();
        unchanged.Document.Body.Length.Should().Be(tail.Length);
        host.Transport.Requests[2].Headers["If-None-Match"].Should().Be("\"whole-v2\"");
    }

    private sealed class MarkerPrefixPolicy : IFetchHtmlPrefixPolicy
    {
        public bool IsPrefixAllowed(Uri destination)
        {
            return destination.AbsolutePath == "/catalog";
        }

        public bool ShouldStopReading(
            Uri destination,
            ReadOnlySpan<byte> prefix,
            int previousLength)
        {
            return prefix.IndexOf("catalog-end"u8) >= 0;
        }
    }

    [Fact]
    public async Task Fetch_ShouldApplyTheSourceRouteRestrictionBeforeTransport()
    {
        var host = new FetchTestHost();

        FetchResponse result = await host.Fetcher.FetchAsync(new FetchRequest
        {
            Uri = new Uri("https://example.com/account"), RobotsPolicyType = RobotsPolicyType.Ignore, DestinationPolicy = new CatalogPolicy(),
        });

        result.OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        host.Transport.Requests.Should().BeEmpty();
        result.ResourceUsage.Requests.Should().Be(0);
    }

    [Fact]
    public async Task Fetch_ShouldRejectARedirectOutsideTheSourceRoutesBeforeFollowingIt()
    {
        var host = new FetchTestHost();
        var redirect = FetchTestHost.Response(HttpStatusCode.Redirect);
        redirect.Headers.Location = new Uri("https://example.com/account");
        host.Transport.Responses.Enqueue(redirect);

        FetchResponse result = await host.Fetcher.FetchAsync(new FetchRequest
        {
            Uri = new Uri("https://example.com/catalog/ad"), RobotsPolicyType = RobotsPolicyType.Ignore, DestinationPolicy = new CatalogPolicy(),
        });

        result.OutcomeType.Should().Be(FetchOutcomeType.InvalidRedirect);
        host.Transport.Requests.Should().ContainSingle().Which.Uri.AbsolutePath.Should().Be("/catalog/ad");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Fetch_ShouldReportTheLoginWall_WhenRobotsOrTheSourceKeepItsSignInPageUnread(bool robots, bool paced)
    {
        var host = new FetchTestHost();
        var redirect = FetchTestHost.Response(HttpStatusCode.Redirect);
        redirect.Headers.Location = new Uri("https://example.com/account/login?next=%2Fcatalog%2Fad");
        host.Transport.SendOverride = (request, _) => Task.FromResult(request.RequestUri!.AbsolutePath == "/robots.txt"
            ? FetchTestHost.Response(body: "User-agent: *\nDisallow: /account/", type: "text/plain") : redirect);

        FetchResponse result = await host.Fetcher.FetchAsync(new FetchRequest
        {
            Uri = new Uri("https://example.com/catalog/ad"), RobotsPolicyType = robots ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore,
            DestinationPolicy = robots ? null : new CatalogPolicy(), Pace = paced ? new RequestPace() : null,
        });

        (result.OutcomeType, result.ChallengeType).Should().Be((FetchOutcomeType.LoginRequired, ChallengeType.LoginWall));
        result.RetryAfter.Should().Be(host.Options.RefusalBackoff);
        host.Hosts.State.PausedUntil.Should().Be(host.Clock.Now + host.Options.RefusalBackoff, "every other page may lead to the same sign-in page");
        host.Transport.Requests.Select(request => request.Uri.AbsolutePath).Should().NotContain("/account/login");
    }

    [Fact]
    public async Task Fetch_ShouldReadThePage_WhenItsRedirectOnlyPassesThroughASignInPage()
    {
        var host = new FetchTestHost();
        foreach (string location in new[] { "/auth/check", "/catalog/ad?checked=1" })
        {
            var redirect = FetchTestHost.Response(HttpStatusCode.Redirect);
            redirect.Headers.Location = new Uri(location, UriKind.Relative);
            host.Transport.Responses.Enqueue(redirect);
        }
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "ad"));

        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/catalog/ad"), RobotsPolicyType = RobotsPolicyType.Ignore });

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Hosts.State.PausedUntil.Should().BeNull();
    }

    private sealed class CatalogPolicy : IFetchDestinationPolicy
    {
        public bool IsAllowed(Uri destination)
        {
            return destination.AbsolutePath.StartsWith("/catalog/", StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task FetchAsync_ShouldNotRequestADisallowedPath_WhenRobotsRefusesIt()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nDisallow: /private", type: "text/plain"));

        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/private/a") });

        result.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        host.Transport.Requests.Should().ContainSingle().Which.Uri.AbsolutePath.Should().Be("/robots.txt");
        host.Transport.Requests[0].Headers["User-Agent"].Should().Be("WoD.Sources/0.1");
    }

    [Fact]
    public async Task FetchAsync_ShouldTreatRobots403AsDisallowAll()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.Forbidden));
        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/a") });

        result.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        host.Transport.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task FetchAsync_ShouldReadThePage_WhenRobotsAnswersWithAGatePage()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "<p>Confirm your age.</p><button>Yes</button>"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response());

        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/a") });

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok, "a gate is a page's answer, and this one holds no rule");
        host.Hosts.State.PausedUntil.Should().BeNull();
    }

    [Fact]
    public async Task FetchAsync_ShouldReuseRobotsCache_AndPreserveConditional304()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.NotFound, string.Empty, "text/plain"));
        var first = FetchTestHost.Response(body: "event");
        first.Headers.ETag = new EntityTagHeaderValue("\"event-v1\"");
        first.Content.Headers.LastModified = host.Clock.Now.AddDays(-1);
        host.Transport.Responses.Enqueue(first);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.NotModified, string.Empty));
        var request = new FetchRequest { Uri = new Uri("https://example.com/event") };

        var original = await host.Fetcher.FetchAsync(request);

        original.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        original.ResourceUsage.Requests.Should().Be(2, "robots and content are separate transport attempts");
        original.ResourceUsage.Bytes.Should().Be(5);

        var again = await host.Fetcher.FetchAsync(request);

        again.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        again.IsNotModified.Should().BeTrue();
        again.ResourceUsage.Requests.Should().Be(1);
        again.ResourceUsage.Bytes.Should().Be(0, "replaying a cached body reads no network bytes");
        again.Document!.StatusCode.Should().Be(304);
        System.Text.Encoding.UTF8.GetString(again.Document.Body.Span).Should().Be("event", "304 replays content even if the first worker died before ingesting it");
        host.Transport.Requests.Should().HaveCount(3);
        host.Transport.Requests[2].Headers["If-None-Match"].Should().Be("\"event-v1\"");
        host.Transport.Requests[2].Headers["If-Modified-Since"].Should().Be(host.Clock.Now.AddDays(-1).ToString("r"));
    }

    [Fact]
    public async Task FetchAsync_ShouldPauseWithoutRetrying_WhenTheHostChallengesIt()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.Forbidden, "<html>Verify you are human: hcaptcha.com</html>"));
        var request = new FetchRequest { Uri = new Uri("https://example.com/event"), RobotsPolicyType = RobotsPolicyType.Ignore };

        var first = await host.Fetcher.FetchAsync(request);
        var second = await host.Fetcher.FetchAsync(request);

        first.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        second.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        second.RetryAfter.Should().Be(TimeSpan.FromMinutes(5));
        second.ResourceUsage.Requests.Should().Be(0);
        host.Transport.Requests.Should().ContainSingle();
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, false)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    [InlineData(HttpStatusCode.Found, false)]
    [InlineData(HttpStatusCode.Found, true)]
    public async Task FetchAsync_ShouldPauseOnCloudflareChallengeHeader(HttpStatusCode status, bool paced)
    {
        var host = new FetchTestHost();
        var response = FetchTestHost.Response(status, "<html>Temporarily unavailable</html>");
        response.Headers.Add("Cf-Mitigated", "challenge");
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(12));
        if (status == HttpStatusCode.Found)
            response.Headers.Location = new Uri("/alternate", UriKind.Relative);
        host.Transport.Responses.Enqueue(response);
        var request = new FetchRequest
        {
            Uri = new Uri("https://example.com/feed.json"),
            RobotsPolicyType = RobotsPolicyType.Ignore,
            Pace = paced ? new RequestPace() : null,
        };

        var first = await host.Fetcher.FetchAsync(request);
        var second = await host.Fetcher.FetchAsync(request);

        first.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        first.Message!.Should().Be("cloudflare_challenge");
        second.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        second.RetryAfter.Should().Be(TimeSpan.FromMinutes(12));
        second.ResourceUsage.Requests.Should().Be(0);
        host.Transport.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task FetchAsync_ShouldWaitAtLeastRetryAfter_WhenThrottled()
    {
        var host = new FetchTestHost();
        var response = FetchTestHost.Response(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(30));
        host.Transport.Responses.Enqueue(response);

        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/a"), RobotsPolicyType = RobotsPolicyType.Ignore });

        result.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        result.RetryAfter.Should().Be(TimeSpan.FromMinutes(30));
        host.Hosts.State.RetryAfterUntil.Should().Be(host.Clock.Now.AddMinutes(30));
        host.Hosts.State.PausedUntil.Should().Be(host.Clock.Now.AddMinutes(30));
    }

    [Fact]
    public async Task FetchAsync_ShouldKeepGoneDistinctFromAnUnavailableHost()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.Gone));
        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/a"), RobotsPolicyType = RobotsPolicyType.Ignore });

        result.OutcomeType.Should().Be(FetchOutcomeType.Gone);
        result.Document!.StatusCode.Should().Be(410);
    }

    [Fact]
    public async Task FetchAsync_ShouldCountEveryAllowedRedirectHop()
    {
        var host = new FetchTestHost();
        var redirect = FetchTestHost.Response(HttpStatusCode.Redirect, "redirect");
        redirect.Headers.Location = new Uri("/final", UriKind.Relative);
        host.Transport.Responses.Enqueue(redirect);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "event"));
        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/start"), RobotsPolicyType = RobotsPolicyType.Ignore });

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Document!.FinalUrl.AbsolutePath.Should().Be("/final");
        result.ResourceUsage.Requests.Should().Be(2);
        result.ResourceUsage.Bytes.Should().Be(13);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false, "/robots.txt")]
    [InlineData(2, false, "/robots.txt", "/event")]
    [InlineData(3, false, "/robots.txt", "/event", "/moved")]
    [InlineData(3, true, "/robots.txt", "/event", "/moved")]
    public async Task FetchAsync_ShouldStopBeforeTheRequestItMayNotSend_AndBlameNobody(
        int budget,
        bool paced,
        params string[] sent)
    {
        static HttpResponseMessage Redirect(string location)
        {
            return new(HttpStatusCode.Redirect) { Headers = { Location = new Uri(location, UriKind.Relative) } };
        }

        var host = new FetchTestHost();
        host.Transport.SendOverride = (request, _) => Task.FromResult(request.RequestUri!.AbsolutePath switch
        {
            "/robots.txt" => FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"),
            "/event" => Redirect("/moved"),
            "/moved" => Redirect("/final"),
            _ => FetchTestHost.Response(),
        });
        var request = new FetchRequest { Uri = new Uri("https://example.com/event"), Pace = paced ? new RequestPace() : null };

        var stopped = await host.Fetcher.FetchAsync(request with { MaxRequests = budget });

        (stopped.OutcomeType, stopped.IsDeferred, stopped.ResourceUsage.Requests).Should().Be((FetchOutcomeType.FetchTimeout, true, budget));
        host.Transport.Requests.Select(item => item.Uri.AbsolutePath).Should().Equal(sent);
        (host.Hosts.State.PausedUntil, host.Hosts.State.ConsecutiveFailures).Should().Be(((DateTimeOffset?)null, 0));
        host.Hosts.Disposals.Should().Be(host.Hosts.Acquisitions);
        // The robots it read are kept, so the next fetch has less to send.
        var read = await host.Fetcher.FetchAsync(request with { MaxRequests = budget == 0 ? 4 : 3 });
        (read.OutcomeType, read.ResourceUsage.Requests).Should().Be((FetchOutcomeType.Ok, budget == 0 ? 4 : 3));
    }

    [Fact]
    public async Task FetchAsync_ShouldKeepCookieRunsOutOfTheSharedConditionalCache()
    {
        var host = new FetchTestHost();
        var first = FetchTestHost.Response();
        first.Headers.ETag = new EntityTagHeaderValue("\"public\"");
        host.Transport.Responses.Enqueue(first);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "anonymous session"));
        var request = new FetchRequest { Uri = new Uri("https://example.com/a"), RobotsPolicyType = RobotsPolicyType.Ignore };
        await host.Fetcher.FetchAsync(request);
        await host.Fetcher.FetchAsync(request with { Cookies = new CookieContainer() });

        host.Transport.Requests[1].Headers.Should().NotContainKey("If-None-Match");
    }

    [Fact]
    public async Task FetchAsync_ShouldForgetOlderValidators_WhenTheResponseBecomesPrivate()
    {
        var host = new FetchTestHost();
        var first = FetchTestHost.Response();
        first.Headers.ETag = new EntityTagHeaderValue("\"public\"");
        var second = FetchTestHost.Response(body: "private content");
        second.Headers.CacheControl = new CacheControlHeaderValue { Private = true };
        host.Transport.Responses.Enqueue(first);
        host.Transport.Responses.Enqueue(second);
        host.Transport.Responses.Enqueue(FetchTestHost.Response());
        var request = new FetchRequest { Uri = new Uri("https://example.com/a"), RobotsPolicyType = RobotsPolicyType.Ignore };
        await host.Fetcher.FetchAsync(request);
        await host.Fetcher.FetchAsync(request);
        await host.Fetcher.FetchAsync(request);

        host.Transport.Requests[1].Headers.Should().ContainKey("If-None-Match");
        host.Transport.Requests[2].Headers.Should().NotContainKey("If-None-Match");
    }

    [Fact]
    public async Task FetchAsync_ShouldRefuseContent_WhenRobotsIsTemporarilyUnavailable()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.ServiceUnavailable, "busy", "text/plain"));
        var response = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/a") });

        response.OutcomeType.Should().Be(FetchOutcomeType.HttpError);
        response.ResourceUsage.Requests.Should().Be(1);
        host.Transport.Requests.Should().ContainSingle().Which.Uri.AbsolutePath.Should().Be("/robots.txt");
    }

    [Theory]
    [InlineData("https://other.example/a")]
    [InlineData("http://example.com/a")]
    [InlineData("file:///etc/passwd")]
    [InlineData("https://user:password@example.com/a")]
    public async Task FetchAsync_ShouldRejectUnsafeRedirects_BeforeConnecting(string location)
    {
        var host = new FetchTestHost();
        var response = FetchTestHost.Response(HttpStatusCode.Redirect);
        response.Headers.Location = new Uri(location);
        host.Transport.Responses.Enqueue(response);

        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/event"), RobotsPolicyType = RobotsPolicyType.Ignore });

        result.OutcomeType.Should().Be(FetchOutcomeType.InvalidRedirect);
        host.Transport.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task FetchAsync_ShouldEnforceAByteLimit_WithoutReturningPartialContent()
    {
        var host = new FetchTestHost();
        host.Options.MaximumResponseBytes = 4;
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "too much content"));
        var result = await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/a"), RobotsPolicyType = RobotsPolicyType.Ignore });

        result.OutcomeType.Should().Be(FetchOutcomeType.ResponseTooLarge);
        result.Document!.Body.ToArray().Should().BeEmpty();
    }

    [Fact]
    public async Task FetchAsync_ShouldPersistTheRequestedMinimumGap()
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response());
        await host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/a"), RobotsPolicyType = RobotsPolicyType.Ignore, MinDelay = TimeSpan.FromSeconds(9) });

        host.Hosts.State.NextAllowedAt.Should().Be(host.Clock.Now.AddSeconds(9));
    }

    [Fact]
    public async Task FetchAsync_ShouldCancelWhileWaitingForAHost_WithoutSending()
    {
        var host = new FetchTestHost();
        host.Hosts.State.NextAllowedAt = host.Clock.Now.AddSeconds(20);
        using var cancellation = new CancellationTokenSource();
        var fetch = host.Fetcher.FetchAsync(new FetchRequest { Uri = new Uri("https://example.com/a"), RobotsPolicyType = RobotsPolicyType.Ignore }, cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);
        host.Transport.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("(anonymous)")]
    public void AddSourceCollection_ShouldRejectAnAnonymousUserAgent_AndAnImpoliteGap(string userAgent)
    {
        var services = new ServiceCollection();
        services.AddSourceCollection(options => { options.UserAgent = userAgent; options.MinimumDelay = TimeSpan.Zero; });
        using var provider = services.BuildServiceProvider();
        var read = () => provider.GetRequiredService<IOptions<SourceFetchOptions>>().Value;
        read.Should().Throw<OptionsValidationException>().Which.Failures.Should().HaveCount(2);
    }
}
