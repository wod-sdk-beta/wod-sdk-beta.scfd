using System.Net;
using System.Net.Http.Headers;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Testing.Http;

using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Collection.Tests.Unit.Fetching;

public sealed class FetchTransportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fetch_ShouldCheckPauseBeforeAcquiringRoute_WhenHostBackoffIsActive(bool retryAfter)
    {
        var (host, factory) = Create();
        if (retryAfter) host.Hosts.State.RetryAfterUntil = host.Clock.Now.AddMinutes(5);
        else host.Hosts.State.PausedUntil = host.Clock.Now.AddMinutes(5);
        host.Hosts.State.PauseReason = nameof(FetchOutcomeType.RateLimited);
        factory.AcquisitionFailure = new InvalidOperationException("A route must not be acquired.");

        var result = await host.Fetcher.FetchAsync(Request());

        result.OutcomeType.Should().Be(FetchOutcomeType.RateLimited); result.RetryAfter.Should().Be(TimeSpan.FromMinutes(5));
        factory.Acquisitions.Should().Be(0); host.Transport.Requests.Should().BeEmpty();
        host.Hosts.Disposals.Should().Be(1);
    }

    [Fact]
    public async Task Fetch_ShouldReturnUnavailableWithoutDirectFallback_WhenTheConfiguredRouteCannotBeAcquired()
    {
        var (host, factory) = Create();
        factory.AcquisitionFailure = new FetchTransportUnavailableException("provider-secret test-only");
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "A direct fallback must never read this."));

        var result = await host.Fetcher.FetchAsync(Request());

        result.OutcomeType.Should().Be(FetchOutcomeType.CapabilityUnavailable); result.ResourceUsage.Requests.Should().Be(0);
        result.Message!.Should().NotContain("provider-secret");
        factory.Acquisitions.Should().Be(1); factory.Leases.Should().BeEmpty();
        host.Transport.Requests.Should().BeEmpty(); host.Hosts.Disposals.Should().Be(1);
    }

    [Theory]
    [InlineData("ok", FetchOutcomeType.Ok)]
    [InlineData("robots", FetchOutcomeType.RobotsDisallowed)]
    [InlineData("origin", FetchOutcomeType.InvalidRedirect)]
    [InlineData("network", FetchOutcomeType.NetworkError)]
    [InlineData("oversize", FetchOutcomeType.ResponseTooLarge)]
    [InlineData("cancel", FetchOutcomeType.Ok)]
    public async Task Fetch_ShouldDisposeRouteAndHostLeases_WhenTheOperationEnds(string scenario, FetchOutcomeType expected)
    {
        var (host, factory) = Create();
        using var cancellation = new CancellationTokenSource();
        var request = Request();
        switch (scenario)
        {
            case "robots":
                request = request with { RobotsPolicyType = RobotsPolicyType.Obey };
                host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nDisallow: /", type: "text/plain"));
                break;
            case "origin": factory.AllowDestination = _ => false; break;
            case "network":
                host.Transport.SendOverride = (_, _) => Task.FromException<HttpResponseMessage>(new HttpRequestException("connection failed"));
                break;
            case "cancel":
                host.Transport.SendOverride = (_, token) => { cancellation.Cancel(); return Task.FromCanceled<HttpResponseMessage>(token); };
                break;
            default:
                if (scenario == "oversize") host.Options.MaximumResponseBytes = 1;
                host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "content"));
                break;
        }

        if (scenario == "cancel")
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => host.Fetcher.FetchAsync(request, cancellation.Token));
        else
            (await host.Fetcher.FetchAsync(request, cancellation.Token)).OutcomeType.Should().Be(expected);

        factory.Leases.Should().ContainSingle().Which.IsDisposed.Should().BeTrue();
        host.Hosts.Acquisitions.Should().Be(1, "a failure is recorded under the lease it was sent under"); host.Hosts.Disposals.Should().Be(1);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Fetch_ShouldKeepPublicValidatorsAndBodyIsolated_WhenTheSelectedRouteIsPrivate(bool privateRoute, bool sessionCookies)
    {
        var (host, factory) = Create();
        var first = FetchTestHost.Response(body: "public-body");
        first.Headers.ETag = new EntityTagHeaderValue("\"public-v1\"");
        var second = FetchTestHost.Response(body: "private-body");
        second.Headers.ETag = new EntityTagHeaderValue("\"private-v1\"");
        host.Transport.Responses.Enqueue(first);
        host.Transport.Responses.Enqueue(second);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.NotModified, string.Empty));
        await host.Fetcher.FetchAsync(Request());
        factory.IsPrivate = privateRoute;
        factory.SessionCookies = sessionCookies ? new CookieContainer() : null;

        var privateResponse = await host.Fetcher.FetchAsync(Request());
        factory.IsPrivate = false; factory.SessionCookies = null;
        var publicResponse = await host.Fetcher.FetchAsync(Request());

        privateResponse.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Transport.Requests[1].Headers.Should().NotContainKey("If-None-Match");
        host.Transport.Requests[2].Headers["If-None-Match"].Should().Be("\"public-v1\"");
        publicResponse.IsNotModified.Should().BeTrue();
        Encoding.UTF8.GetString(publicResponse.Document!.Body.Span).Should().Be("public-body");
        factory.Leases.Should().OnlyContain(lease => lease.IsDisposed);
    }

    [Fact]
    public async Task Fetch_ShouldKeepPublicRobotsUnchanged_WhenAPrivateRouteReadsDifferentRules()
    {
        var (host, factory) = Create();
        const string publicRobots = "User-agent: *\nDisallow: /public-only";
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: publicRobots, type: "text/plain"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "public"));
        var request = Request() with { RobotsPolicyType = RobotsPolicyType.Obey };
        await host.Fetcher.FetchAsync(request);
        factory.IsPrivate = true; factory.IsCachingRobots = true;
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nDisallow: /private-only", type: "text/plain"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "private"));

        var privateResponse = await host.Fetcher.FetchAsync(request);
        factory.IsPrivate = false; factory.IsCachingRobots = false;
        var publicResponse = await host.Fetcher.FetchAsync(request with { Uri = new Uri("https://example.com/public-only") });

        privateResponse.OutcomeType.Should().Be(FetchOutcomeType.Ok); privateResponse.ResourceUsage.Requests.Should().Be(2, "the route's first fetch reads its own robots");
        host.Hosts.State.Robots["https://example.com"].Body.Should().Be(publicRobots);
        publicResponse.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed); publicResponse.ResourceUsage.Requests.Should().Be(0);
        host.Transport.Requests.Should().HaveCount(4);
    }

    [Fact]
    public async Task Fetch_ShouldReadRobotsOncePerRoute_WhenAFixedProxyRouteFetchesTheSameHostAgain()
    {
        var (host, factory) = Create();
        factory.IsPrivate = true; factory.IsCachingRobots = true; factory.RouteKey = "olx-ip-server";
        var request = Request() with { RobotsPolicyType = RobotsPolicyType.Obey };
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nDisallow: /secret", type: "text/plain"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "first"));
        var first = await host.Fetcher.FetchAsync(request);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "second"));
        var second = await host.Fetcher.FetchAsync(request with { Uri = new Uri("https://example.com/other") });
        factory.RouteKey = "other-route";
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "third"));
        var third = await host.Fetcher.FetchAsync(request with { Uri = new Uri("https://example.com/secret") });
        factory.RouteKey = "olx-ip-server";
        var fourth = await host.Fetcher.FetchAsync(request with { Uri = new Uri("https://example.com/secret") });

        first.ResourceUsage.Requests.Should().Be(2); first.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        second.ResourceUsage.Requests.Should().Be(1, "the same host on the same route reads robots from the cache"); second.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        third.ResourceUsage.Requests.Should().Be(2, "another route key reads its own robots"); third.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        fourth.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed, "the cached rules still bind"); fourth.ResourceUsage.Requests.Should().Be(0);
        host.Transport.Requests.Select(item => item.Uri.AbsolutePath).Should().Equal("/robots.txt", "/event", "/other", "/robots.txt", "/secret");
        host.Hosts.State.Robots.Should().BeEmpty("a route's robots never reach the host's own state");
        factory.Leases.Should().OnlyContain(lease => lease.IsDisposed);
    }

    [Fact]
    public async Task Fetch_ShouldWaitOnItsFixedRouteAndTryNoOther_WhenTheSiteRefusesIt()
    {
        var (host, factory) = Create();
        factory.IsPrivate = true; factory.RouteKey = "olx-ip-server";
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.Forbidden, "<html>Access denied</html>"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "event"));

        var refused = await host.Fetcher.FetchAsync(Request());
        var paused = await host.Fetcher.FetchAsync(Request());
        int routes = factory.Acquisitions;
        host.Clock.Now += host.Options.RefusalBackoff;
        var read = await host.Fetcher.FetchAsync(Request());

        refused.OutcomeType.Should().Be(FetchOutcomeType.Blocked);
        (paused.OutcomeType, paused.ResourceUsage.Requests).Should().Be((FetchOutcomeType.Blocked, 0L));
        routes.Should().Be(1, "a paused host is asked through no route");
        read.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        factory.Leases.Should().OnlyContain(lease => lease.RouteKey == "olx-ip-server" && lease.IsDisposed);
    }

    [Fact]
    public async Task Fetch_ShouldStopAtTheLoginWall_WhenItsRoutesSessionIsNoLongerSignedIn()
    {
        var (host, factory) = Create();
        factory.IsPrivate = true; factory.SessionCookies = new CookieContainer();
        factory.SessionCookies.Add(new Uri("https://example.com"), new Cookie("session", "test-only"));
        var redirect = FetchTestHost.Response(HttpStatusCode.Redirect);
        redirect.Headers.Location = new Uri("/login?next=%2Fevent", UriKind.Relative);
        host.Transport.Responses.Enqueue(redirect);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "<html><h1>Welcome</h1></html>"));

        var walled = await host.Fetcher.FetchAsync(Request());
        var paused = await host.Fetcher.FetchAsync(Request());

        (walled.OutcomeType, walled.ChallengeType).Should().Be((FetchOutcomeType.LoginRequired, ChallengeType.LoginWall));
        (paused.OutcomeType, paused.ChallengeType, paused.ResourceUsage.Requests).Should().Be((FetchOutcomeType.LoginRequired, ChallengeType.LoginWall, 0L));
        host.Transport.Requests.Select(request => request.Uri.AbsolutePath).Should().Equal("/event", "/login");
        host.Transport.Requests[0].Headers["Cookie"].Should().Be("session=test-only");
    }

    [Fact]
    public async Task Fetch_ShouldReadRouteRobotsAgain_WhenTheirLifetimeEnded()
    {
        var (host, factory) = Create();
        factory.IsPrivate = true; factory.IsCachingRobots = true;
        var request = Request() with { RobotsPolicyType = RobotsPolicyType.Obey };
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "one"));
        await host.Fetcher.FetchAsync(request);
        host.Clock.Now = host.Clock.Now.AddHours(23);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "two"));
        var cached = await host.Fetcher.FetchAsync(request);
        host.Clock.Now = host.Clock.Now.AddHours(2);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nDisallow: /event", type: "text/plain"));
        var expired = await host.Fetcher.FetchAsync(request);

        cached.ResourceUsage.Requests.Should().Be(1);
        expired.ResourceUsage.Requests.Should().Be(1, "the expired rules were read again, and they disallow the page");
        expired.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        host.Transport.Requests.Count(item => item.Uri.AbsolutePath == "/robots.txt").Should().Be(2);
    }

    [Fact]
    public async Task Fetch_ShouldKeepARouteCrawlDelayBindingFromTheCache()
    {
        var (host, factory) = Create();
        factory.IsPrivate = true; factory.IsCachingRobots = true; factory.RouteKey = "olx-ip-server";
        host.RouteRobots.For("example.com", "olx-ip-server")["https://example.com"] =
            new RobotsAnswer(200, "User-agent: *\nCrawl-delay: 5\nAllow: /", host.Clock.Now, null, 0);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "page"));

        var result = await host.Fetcher.FetchAsync(Request() with { RobotsPolicyType = RobotsPolicyType.Obey, Pace = new RequestPace { Gap = TimeSpan.Zero } });

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok); result.ResourceUsage.Requests.Should().Be(1);
        (host.Hosts.State.NextAllowedAt - host.Clock.Now).Should().Be(TimeSpan.FromSeconds(5));
        host.Transport.Requests.Select(item => item.Uri.AbsolutePath).Should().Equal("/event");
    }

    [Fact]
    public async Task Fetch_ShouldReadRobotsForEachFetch_WhenTheRouteCarriesASessionJar()
    {
        var (host, factory) = Create();
        factory.IsPrivate = true; factory.IsCachingRobots = true; factory.SessionCookies = new CookieContainer();
        var request = Request() with { RobotsPolicyType = RobotsPolicyType.Obey };
        for (int read = 0; read < 2; read++)
        {
            host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
            host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "page"));
            (await host.Fetcher.FetchAsync(request)).ResourceUsage.Requests.Should().Be(2);
        }

        host.Transport.Requests.Count(item => item.Uri.AbsolutePath == "/robots.txt").Should().Be(2);
    }

    [Fact]
    public async Task Fetch_ShouldReadRobotsForEachFetch_WhenTheRequestCarriesAuthorization()
    {
        var (host, factory) = Create();
        factory.IsPrivate = true; factory.IsCachingRobots = true;
        using var client = new HttpClient(new SourceFetchHandler(factory, host.Hosts, host.Options, new GenericChallengeDetector(new UtcClock(host.Clock)),
            new UtcClock(host.Clock), host.Clock, null, host.RouteRobots));
        for (int read = 0; read < 2; read++)
        {
            host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
            host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "page"));
            using var message = new HttpRequestMessage(HttpMethod.Get, "https://example.com/event");
            message.Headers.TryAddWithoutValidation("Authorization", "Bearer test-only");
            message.Options.Set(SourceFetchMetadata.RequestKey, Request() with { RobotsPolicyType = RobotsPolicyType.Obey });
            using var reply = await client.SendAsync(message);

            reply.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        host.Transport.Requests.Count(item => item.Uri.AbsolutePath == "/robots.txt").Should().Be(2);
    }

    [Fact]
    public async Task Fetch_ShouldReadPrivateRobotsAgain_WhenAnotherSessionUsesTheSameHost()
    {
        var (host, factory) = Create();
        factory.IsPrivate = true;
        factory.SessionCookies = new CookieContainer();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nDisallow: /", type: "text/plain"));
        var request = Request() with { RobotsPolicyType = RobotsPolicyType.Obey };
        var first = await host.Fetcher.FetchAsync(request);
        factory.SessionCookies = new CookieContainer();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "second session"));

        var second = await host.Fetcher.FetchAsync(request);

        first.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed); second.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Transport.Requests.Count(item => item.Uri.AbsolutePath == "/robots.txt").Should().Be(2);
        host.Hosts.State.Robots.Should().BeEmpty();
        factory.Leases.Should().OnlyContain(lease => lease.IsDisposed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fetch_ShouldRejectDifferentOriginBeforeSending_WhenContentOrRobotsRedirectsToAnotherPort(bool robots)
    {
        var (host, factory) = Create();
        factory.IsPrivate = true;
        factory.SessionCookies = new CookieContainer();
        factory.SessionCookies.Add(new Uri("https://example.com"), new Cookie("session", "test-only"));
        var redirect = FetchTestHost.Response(HttpStatusCode.Redirect);
        redirect.Headers.Location = new Uri("https://example.com:8443/other");
        host.Transport.Responses.Enqueue(redirect);

        var result = await host.Fetcher.FetchAsync(Request() with { RobotsPolicyType = robots ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore });

        result.OutcomeType.Should().Be(FetchOutcomeType.InvalidRedirect);
        host.Transport.Requests.Should().ContainSingle();
        host.Transport.Requests[0].Headers.Should().ContainKey("Cookie");
        factory.Leases.Should().ContainSingle().Which.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task Fetch_ShouldUseOneLeaseAcrossRobotsAndApprovedRedirects_WhenTheyStayInTheOrigin()
    {
        var (host, factory) = Create();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
        var redirect = FetchTestHost.Response(HttpStatusCode.Redirect);
        redirect.Headers.Location = new Uri("/final", UriKind.Relative);
        host.Transport.Responses.Enqueue(redirect);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "final"));

        var result = await host.Fetcher.FetchAsync(Request() with { RobotsPolicyType = RobotsPolicyType.Obey });

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok); result.Document!.FinalUrl.AbsolutePath.Should().Be("/final");
        factory.Acquisitions.Should().Be(1); factory.Leases.Should().ContainSingle().Which.IsDisposed.Should().BeTrue();
        host.Transport.Requests.Select(item => item.Uri.AbsolutePath).Should().Equal("/robots.txt", "/event", "/final");
    }

    [Fact]
    public async Task DirectRoute_ShouldRestrictOriginsAndAllowOnlyDefaultPortHttpsUpgrade()
    {
        var factory = new DirectFetchTransportFactory(new SingleClientHttpClientFactory(new FetchTestHost.ScriptedTransport()));
        await using var secure = await factory.AcquireAsync(new Uri("https://example.com/event"));

        secure.IsAllowed(new Uri("https://example.com/final")).Should().BeTrue();
        foreach (var url in new[] { "https://example.com:8443/final", "https://other.example/final", "http://example.com/final", "https://user:password@example.com/final" })
            secure.IsAllowed(new Uri(url)).Should().BeFalse();
        await using var plain = await factory.AcquireAsync(new Uri("http://example.com/event"));

        plain.IsAllowed(new Uri("https://example.com/final")).Should().BeTrue();
        plain.IsAllowed(new Uri("https://example.com:8443/final")).Should().BeFalse();

        await using var nonstandard = await factory.AcquireAsync(new Uri("http://example.com:8080/event"));

        nonstandard.IsAllowed(new Uri("https://example.com/final")).Should().BeFalse();
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    public async Task FetchAsync_ShouldPauseTheHost_WhenASentRequestGetsNoReply(
        bool paced,
        bool robots,
        bool ownRobots)
    {
        var host = new FetchTestHost();
        host.Options.Timeout = TimeSpan.FromMilliseconds(600);
        host.Transport.SendOverride = async (_, cancellation) =>
        {
            await Task.Delay(Timeout.Infinite, cancellation);
            return FetchTestHost.Response();
        };
        var request = Request() with
        {
            RobotsPolicyType = robots ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore, Pace = paced ? new RequestPace() : null,
            Cookies = ownRobots ? new CookieContainer() : null,
        };

        var hung = await host.Fetcher.FetchAsync(request);
        var next = await host.Fetcher.FetchAsync(request);

        hung.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        hung.IsDeferred.Should().BeFalse("the host was asked and did not answer, for the page or for the robots.txt before it");
        hung.RetryAfter.Should().Be(robots ? host.Options.RefusalBackoff : null);
        host.Hosts.State.PauseReason.Should().Be(nameof(FetchOutcomeType.FetchTimeout));
        host.Hosts.State.PausedUntil.Should().Be(host.Clock.Now + host.Options.RefusalBackoff);
        next.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        next.IsDeferred.Should().BeTrue("a read that only finds the host paused was not asked for");
        next.RetryAfter.Should().Be(host.Options.RefusalBackoff);
        next.ResourceUsage.Requests.Should().Be(0, "the paused host is not asked again");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldNotPauseTheHost_WhenTheDeadlineEndsBeforeTheRequestIsSent(bool paced)
    {
        var host = new FetchTestHost();
        host.Options.Timeout = TimeSpan.FromMilliseconds(200);
        host.Hosts.State.NextAllowedAt = host.Clock.Now.AddSeconds(30);

        var result = await host.Fetcher.FetchAsync(Request() with { Pace = paced ? new RequestPace() : null });

        result.OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);
        host.Transport.Requests.Should().BeEmpty();
        host.Hosts.State.PausedUntil.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldNotPauseTheHost_WhenOurOwnWaitLeftItsReplyTooLittleTime(bool paced)
    {
        var host = new FetchTestHost();
        host.Options.Timeout = TimeSpan.FromSeconds(1);
        host.Transport.SendOverride = async (_, cancellation) =>
        {
            await Task.Delay(Timeout.Infinite, cancellation);
            return FetchTestHost.Response();
        };
        var held = await host.Hosts.AcquireAsync("example.com", CancellationToken.None);
        var fetch = host.Fetcher.FetchAsync(Request() with { Pace = paced ? new RequestPace() : null });
        await Task.Delay(700); // Another fetch keeps the host locked for most of the deadline.
        await held.DisposeAsync();

        (await fetch).OutcomeType.Should().Be(FetchOutcomeType.FetchTimeout);

        host.Hosts.State.PausedUntil.Should().BeNull("the host had a third of the deadline to answer");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task FetchAsync_ShouldSaveTheStartItTakes_BeforeItSendsAnything(bool paced, bool robots)
    {
        var host = new FetchTestHost { Clock = { IsSkippingWaits = true } };
        host.Options.MinimumDelay = TimeSpan.FromSeconds(2);
        var saved = new List<TimeSpan>();
        host.Transport.SendOverride = (_, _) =>
        {
            saved.Add(host.Hosts.State.NextAllowedAt - host.Clock.Now);
            return Task.FromResult(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
        };

        await host.Fetcher.FetchAsync(Request() with
        {
            RobotsPolicyType = robots ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore, Pace = paced ? new RequestPace() : null,
        });

        saved.Should().HaveCount(robots ? 2 : 1).And.OnlyContain(gap => gap == host.Options.MinimumDelay, "a worker that dies in flight leaves its gap behind");
    }

    [Fact]
    public async Task FetchAsync_ShouldReadRobotsFromItsStartAgain_WhenItsRedirectLeftTheHost()
    {
        var host = new FetchTestHost();
        foreach (string location in new[] { "https://example.com/moved", "https://elsewhere.example/robots.txt" })
        {
            var redirect = FetchTestHost.Response(HttpStatusCode.MovedPermanently);
            redirect.Headers.Location = new Uri(location);
            host.Transport.Responses.Enqueue(redirect);
        }
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nAllow: /", type: "text/plain"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response());
        var request = Request() with { RobotsPolicyType = RobotsPolicyType.Obey };

        var refused = await host.Fetcher.FetchAsync(request);
        var read = await host.Fetcher.FetchAsync(request);

        refused.OutcomeType.Should().Be(FetchOutcomeType.InvalidRedirect);
        read.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Transport.Requests.Select(item => item.Uri.AbsolutePath).Should().Equal("/robots.txt", "/moved", "/robots.txt", "/event");
    }

    [Fact]
    public async Task FetchAsync_ShouldSendNothing_WhenItsRouteMayNotReachTheStoredRobotsRedirect()
    {
        var (host, _) = Create();
        host.Hosts.State.Robots["https://example.com"] = new RobotsAnswer(301, null, host.Clock.Now, new Uri("https://example.com:8443/robots.txt"), 1);

        var result = await host.Fetcher.FetchAsync(Request() with { RobotsPolicyType = RobotsPolicyType.Obey });

        result.OutcomeType.Should().Be(FetchOutcomeType.CapabilityUnavailable);
        host.Transport.Requests.Should().BeEmpty("another route stored that redirect, and this one may not follow it");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldReadRobotsWithoutItsNulCharacters_WhenItJudgesTheFirstPage(bool paced)
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "User-agent: *\nDis\0allow: /", type: "text/plain"));

        var result = await host.Fetcher.FetchAsync(Request() with { RobotsPolicyType = RobotsPolicyType.Obey, Pace = paced ? new RequestPace() : null });

        result.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        host.Hosts.State.Robots["https://example.com"].Body.Should().Be("User-agent: *\nDisallow: /");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FetchAsync_ShouldNotPauseTheHost_WhenTheCallerCancelsASentRequest(bool paced)
    {
        var host = new FetchTestHost();
        using var cancellation = new CancellationTokenSource();
        host.Transport.SendOverride = (_, token) => { cancellation.Cancel(); return Task.FromCanceled<HttpResponseMessage>(token); };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => host.Fetcher.FetchAsync(Request() with { Pace = paced ? new RequestPace() : null }, cancellation.Token));

        host.Hosts.State.PausedUntil.Should().BeNull();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task FetchAsync_ShouldRefuseTheRedirect_WhenItsLocationIsNotAUrl(bool paced, bool robots)
    {
        var host = new FetchTestHost();
        var redirect = FetchTestHost.Response(HttpStatusCode.Redirect);
        redirect.Headers.TryAddWithoutValidation("Location", "//").Should().BeTrue();
        host.Transport.Responses.Enqueue(redirect);

        var result = await host.Fetcher.FetchAsync(Request() with
        {
            RobotsPolicyType = robots ? RobotsPolicyType.Obey : RobotsPolicyType.Ignore, Pace = paced ? new RequestPace() : null,
        });

        result.OutcomeType.Should().Be(FetchOutcomeType.InvalidRedirect);
        host.Transport.Requests.Should().ContainSingle();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    public async Task FetchAsync_ShouldRefuseForTheRefusalPauseOnly_WhenRobotsIsForbidden(HttpStatusCode status, bool paced)
    {
        var host = new FetchTestHost();
        host.Transport.Responses.Enqueue(FetchTestHost.Response(status));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.NotFound, string.Empty, "text/plain"));
        host.Transport.Responses.Enqueue(FetchTestHost.Response(body: "event"));
        var request = Request() with { RobotsPolicyType = RobotsPolicyType.Obey, Pace = paced ? new RequestPace() : null };

        var refused = await host.Fetcher.FetchAsync(request);
        var paused = await host.Fetcher.FetchAsync(request);
        var pausedUntil = host.Hosts.State.PausedUntil;
        host.Clock.Now += host.Options.RefusalBackoff;
        var later = await host.Fetcher.FetchAsync(request);

        refused.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        paused.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        paused.ResourceUsage.Requests.Should().Be(0);
        pausedUntil.Should().Be(host.Clock.Now);
        later.OutcomeType.Should().Be(FetchOutcomeType.Ok, "the refusal is read again once its pause ends, not a day later");
        host.Transport.Requests.Select(item => item.Uri.AbsolutePath).Should().Equal("/robots.txt", "/robots.txt", "/event");
    }

    [Fact]
    public void AddSourceCollection_ShouldRetainAnExplicitTransportFactory_WhenTheHostRegistersOne()
    {
        var (_, factory) = Create();
        var services = new ServiceCollection().AddSingleton<IFetchTransportFactory>(factory);
        services.AddSourceCollection();
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IFetchTransportFactory>().Should().BeSameAs(factory);
    }

    private static (FetchTestHost Host, Routes Factory) Create()
    {
        var host = new FetchTestHost();
        var routes = new Routes(host.Transport);
        host.TransportFactory = routes;
        return (host, routes);
    }

    private static FetchRequest Request()
    {
        return new() { Uri = new Uri("https://example.com/event"), RobotsPolicyType = RobotsPolicyType.Ignore };
    }

    private sealed class Routes(HttpMessageHandler handler) : IFetchTransportFactory
    {
        internal int Acquisitions { get; private set; }
        internal List<Route> Leases { get; } = [];
        internal Exception? AcquisitionFailure { get; set; }
        internal bool IsPrivate { get; set; }
        internal bool IsCachingRobots { get; set; }
        internal string RouteKey { get; set; } = "test-route";
        internal CookieContainer? SessionCookies { get; set; }
        internal Func<Uri, bool>? AllowDestination { get; set; }

        public ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            Acquisitions++;

            if (AcquisitionFailure is { } failure) throw failure;

            var route = new Route(new HttpClient(handler, disposeHandler: false), destination, IsPrivate, SessionCookies ?? runCookies, AllowDestination,
                IsCachingRobots, RouteKey);
            Leases.Add(route);
            return ValueTask.FromResult<IFetchTransportLease>(route);
        }
    }

    private sealed class Route(
        HttpClient client,
        Uri origin,
        bool isPrivate,
        CookieContainer? cookies,
        Func<Uri, bool>? allows,
        bool isCachingRobots,
        string routeKey) : IFetchTransportLease
    {
        internal bool IsDisposed { get; private set; }
        public HttpClient Client => client;
        public CookieContainer? Cookies => cookies;
        public bool IsPrivate => isPrivate;
        public string RouteKey => routeKey;
        public bool IsRobotsCachedByRoute => isCachingRobots;

        public bool IsAllowed(Uri destination)
        {
            return allows?.Invoke(destination)
                ?? destination.GetLeftPart(UriPartial.Authority).Equals(origin.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
        }

        public ValueTask DisposeAsync() { IsDisposed = true; Client.Dispose(); return ValueTask.CompletedTask; }
    }
}
