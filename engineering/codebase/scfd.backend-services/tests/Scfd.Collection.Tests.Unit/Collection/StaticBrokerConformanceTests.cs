using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

/// <summary>Runs the broker conformance suite over a static broker and the fake fetcher.</summary>
public sealed class StaticBrokerConformanceTests : SourceCollectionBrokerConformance
{
    private readonly FakePageFetcher pages = new FakePageFetcher()
        .Page(TestRegistry.Catalog, $"item {TestRegistry.Ad("1")}\nitem {TestRegistry.Ad("2")}\nnext https://www.test.uz/catalog?page=2")
        .Page(TestRegistry.Ad("1"), "ad 1");

    public StaticBrokerConformanceTests() => Broker = new TestStaticBroker(new StaticPageCollector(pages));

    protected override ISourceCollectionBroker Broker { get; }

    protected override SourceGetAllRequest CatalogRequest => new() { Url = TestRegistry.Catalog };

    protected override SourceGetByIdRequest ItemRequest => new() { Id = "1" };

    protected override Uri ItemUrl => TestRegistry.Ad("1");

    protected override void AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null) => pages.AnswerEveryRead(outcome, retryAfter);
}
