using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

/// <summary>Runs the broker conformance suite over a browser-rendered broker, the real host gate and the fake renderer.</summary>
public sealed class RenderedBrokerConformanceTests : SourceCollectionBrokerConformance
{
    private readonly GateHost host = new();
    private readonly FakeBrowserRenderer renderer = new FakeBrowserRenderer()
        .Page(TestRegistry.Catalog, $"item {TestRegistry.Ad("1")}")
        .Page(TestRegistry.Ad("1"), "ad 1");

    public RenderedBrokerConformanceTests() => Broker = new TestRenderedBroker(new RenderedPageCollector(host.Gate, renderer, host.Clock));

    protected override ISourceCollectionBroker Broker { get; }

    protected override SourceGetAllRequest CatalogRequest => new() { Url = TestRegistry.Catalog };

    protected override SourceGetByIdRequest ItemRequest => new() { Id = "1" };

    protected override Uri ItemUrl => TestRegistry.Ad("1");

    protected override void AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null)
    {
        switch (outcome)
        {
            case FetchOutcomeType.Gone: renderer.Page(TestRegistry.Ad("1"), string.Empty, 404); break;
            case FetchOutcomeType.RobotsDisallowed: host.Robots = "User-agent: *\nDisallow: /"; break;
            case FetchOutcomeType.RateLimited: renderer.Page(TestRegistry.Ad("1"), string.Empty, 429); break;
            default: renderer.Page(TestRegistry.Ad("1"), string.Empty, 500); break;
        }
    }
}
