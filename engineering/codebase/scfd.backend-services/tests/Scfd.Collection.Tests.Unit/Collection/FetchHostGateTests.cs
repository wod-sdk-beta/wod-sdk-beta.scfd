using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

public sealed class FetchHostGateTests
{
    private readonly GateHost host = new();
    private readonly FakeBrowserRenderer renderer = new();

    private RenderedPageCollector Collector => new(host.Gate, renderer, host.Clock);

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
}
