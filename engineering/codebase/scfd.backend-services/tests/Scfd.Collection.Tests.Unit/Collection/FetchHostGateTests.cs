using System.Net;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

public sealed class FetchHostGateTests
{
    private readonly GateHost host = new();
    private readonly FakeBrowserRenderer renderer = new();

    private RenderedPageCollector Collector => new(host.Gate, renderer, new UtcClock(host.Clock));

    private static PageCollectionRequest Request(Uri url) => new() { Url = url, Readers = [new LineReader()] };

    [Fact]
    public async Task Collect_ShouldRenderOnceAndReadTheDom_WhenRobotsAllowThePage()
    {
        renderer.Page(TestRegistry.Ad("1"), "ad 1");

        var page = await Collector.CollectAsync(Request(TestRegistry.Ad("1")));

        page.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        page.Read!.Captures.Should().ContainSingle().Which.ExternalKey.Should().Be("1");
        renderer.Requests.Should().ContainSingle();
        host.PageRequests.Should().Be(0, "the page is rendered, never fetched");
        host.Transport.Requests.Should().ContainSingle().Which.Uri.AbsolutePath.Should().Be("/robots.txt");
    }

    [Fact]
    public async Task Collect_ShouldNotRender_WhenRobotsDisallowThePage()
    {
        host.Robots = "User-agent: *\nDisallow: /ad/";

        var page = await Collector.CollectAsync(Request(TestRegistry.Ad("1")));

        page.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        renderer.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/robots-main.txt", "/ad/1", false)]
    [InlineData("/robots-main.txt", "/ad/1", true)]
    [InlineData("/", "/", false)]
    [InlineData("/", "/", true)]
    [InlineData("/robots.txt?again", "/robots.txt", false)]
    public async Task Read_ShouldFollowARobotsRedirectOverTheRoute_AndRenderOnlyThePage(
        string location,
        string path,
        bool isAllowed)
    {
        var target = new Uri(TestRegistry.Ad("1"), path);
        host.Transport.SendOverride = (request, _) =>
        {
            var reply = new HttpResponseMessage(host.Transport.Requests.Count == 1 ? HttpStatusCode.MovedPermanently : HttpStatusCode.OK)
            {
                Content = new StringContent(isAllowed ? "User-agent: *\nAllow: /" : "User-agent: *\nDisallow: /"),
            };
            if (reply.StatusCode == HttpStatusCode.MovedPermanently)
                reply.Headers.Location = new Uri(location, UriKind.Relative);

            return Task.FromResult(reply);
        };
        var rendered = new List<Uri>();

        for (int read = 0; read < 2; read++)
        {
            var response = await host.Gate.ReadAsync(new FetchRequest { Uri = target }, (uri, _) =>
            {
                rendered.Add(uri);
                return Task.FromResult(new FetchedDocument
                {
                    RequestUrl = uri, FinalUrl = uri, StatusCode = 200, ContentType = "text/html", Body = "<html>page</html>"u8.ToArray(),
                    FetchedAtUtc = host.Clock.GetUtcNow(),
                });
            });

            response.OutcomeType.Should().Be(isAllowed ? FetchOutcomeType.Ok : FetchOutcomeType.RobotsDisallowed);
        }

        rendered.Should().HaveCount(isAllowed ? 2 : 0).And.OnlyContain(uri => uri == target, "the renderer gets the page alone, once a read");
        host.Transport.Requests.Select(request => request.Uri.PathAndQuery).Should().Equal(["/robots.txt", location], "the rules are read once, over the network");
    }

    [Fact]
    public async Task Collect_ShouldPauseTheHostAndNotRenderAgain_WhenARenderIsRateLimited()
    {
        renderer.Page(TestRegistry.Ad("1"), string.Empty, 429);

        var first = await Collector.CollectAsync(Request(TestRegistry.Ad("1")));
        var second = await Collector.CollectAsync(Request(TestRegistry.Ad("2")));

        first.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        first.RetryAfter.Should().BeGreaterThan(TimeSpan.Zero);
        host.Hosts.State.PausedUntil.Should().BeAfter(host.Clock.GetUtcNow());
        second.OutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        renderer.Requests.Should().ContainSingle("a paused host gets no render");
    }

    [Fact]
    public async Task Collect_ShouldReportCapabilityUnavailableWithoutPausing_WhenTheRendererFails()
    {
        renderer.Fail();

        var page = await Collector.CollectAsync(Request(TestRegistry.Ad("1")));

        page.OutcomeType.Should().Be(FetchOutcomeType.CapabilityUnavailable);
        host.Hosts.State.PausedUntil.Should().BeNull();
    }

    [Fact]
    public async Task Collect_ShouldRefuse_WhenTheRenderLeavesTheHost()
    {
        renderer.Page(TestRegistry.Ad("1"), "ad 1", finalUrl: new Uri("https://elsewhere.uz/ad/1"));

        (await Collector.CollectAsync(Request(TestRegistry.Ad("1")))).OutcomeType.Should().Be(FetchOutcomeType.InvalidRedirect);
    }

    [Fact]
    public async Task Collect_ShouldReportAShellAsUnexpectedContent_WhenTheRenderedPageIsStillAShell()
    {
        renderer.Page(TestRegistry.Ad("1"), "shell");

        (await Collector.CollectAsync(Request(TestRegistry.Ad("1")))).OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
    }

    [Theory]
    [InlineData("/login?next=/ad/1", "ad 1")]
    [InlineData("/account", "<title>Sign in</title><form><input type=\"password\"></form>")]
    public async Task Collect_ShouldReportTheLoginWallAndPauseTheHost_WhenTheRenderEndsAtASignInPage(string landing, string html)
    {
        renderer.Page(TestRegistry.Ad("1"), html, finalUrl: new Uri(TestRegistry.Ad("1"), landing));

        var first = await Collector.CollectAsync(Request(TestRegistry.Ad("1")));
        var second = await Collector.CollectAsync(Request(TestRegistry.Ad("2")));

        (first.OutcomeType, first.ChallengeType).Should().Be((FetchOutcomeType.LoginRequired, ChallengeType.LoginWall));
        first.Read.Should().BeNull("the sign-in page is no ad");
        host.Hosts.State.PausedUntil.Should().BeAfter(host.Clock.GetUtcNow());
        second.OutcomeType.Should().Be(FetchOutcomeType.LoginRequired);
        renderer.Requests.Should().ContainSingle("a paused host gets no render");
    }

    [Theory]
    [InlineData("/ad/1", "/ad/1-two-rooms")]
    [InlineData("/login", "/login?step=2")]
    public async Task Collect_ShouldReadThePage_WhenTheRenderEndsAtNoNewSignInPage(string path, string landing)
    {
        var asked = new Uri(TestRegistry.Ad("1"), path);
        renderer.Page(asked, "ad 1", finalUrl: new Uri(asked, landing));

        (await Collector.CollectAsync(Request(asked))).OutcomeType.Should().Be(FetchOutcomeType.Ok);
        host.Hosts.State.PausedUntil.Should().BeNull();
    }
}
