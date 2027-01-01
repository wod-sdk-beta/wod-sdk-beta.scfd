using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

/// <summary>Runs the broker conformance suite over a rendered broker, the real gate and the fake renderer.</summary>
public sealed class RenderedBrokerConformanceTests : SourceCollectionBrokerConformance
{
    private readonly GateHost _host = new();
    private readonly FakeBrowserRenderer _renderer = new FakeBrowserRenderer()
        .Page(TestRegistry.Catalog, $"item {TestRegistry.Ad("1")}")
        .Page(TestRegistry.Ad("1"), "ad 1");

    public RenderedBrokerConformanceTests()
    {
        Broker = new TestRenderedBroker(new RenderedPageCollector(_host.Gate, _renderer, new UtcClock(_host.Clock)));
    }

    protected override ISourceCollectionBroker Broker { get; }

    protected override SourceGetAllRequest CatalogRequest => new() { Url = TestRegistry.Catalog };

    protected override SourceGetByIdRequest ItemRequest => new() { Id = "1" };

    protected override Uri ItemUrl => TestRegistry.Ad("1");

    protected override void AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null)
    {
        switch (outcome)
        {
            case FetchOutcomeType.Gone: _renderer.Page(TestRegistry.Ad("1"), string.Empty, 404); break;
            case FetchOutcomeType.RobotsDisallowed: _host.Robots = "User-agent: *\nDisallow: /"; break;
            case FetchOutcomeType.RateLimited: _renderer.Page(TestRegistry.Ad("1"), string.Empty, 429); break;
            default: _renderer.Page(TestRegistry.Ad("1"), string.Empty, 500); break;
        }
    }
}
