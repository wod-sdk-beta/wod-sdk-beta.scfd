using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

/// <summary>Runs the broker conformance suite over a static broker and the fake fetcher.</summary>
public sealed class StaticBrokerConformanceTests : SourceCollectionBrokerConformance
{
    private readonly FakePageFetcher _pages = new FakePageFetcher(SystemUtcClock.Instance)
        .Page(TestRegistry.Catalog, $"item {TestRegistry.Ad("1")}\nitem {TestRegistry.Ad("2")}\nnext https://www.test.uz/catalog?page=2")
        .Page(TestRegistry.Ad("1"), "ad 1")
        .Page(TestRegistry.RouteB, $"item {TestRegistry.Ad("3")}");

    public StaticBrokerConformanceTests()
    {
        Broker = new TestStaticBroker(new StaticPageCollector(_pages));
    }

    protected override ISourceCollectionBroker Broker { get; }

    protected override SourceGetAllRequest CatalogRequest => new() { Url = TestRegistry.Catalog };

    protected override SourceGetAllRequest RetiredCategoryRequest => new TestCategoryRequest { ExternalCategory = TestExternalCategoryType.Studios };

    protected override Uri RetiredCategorySuccessorPage => TestRegistry.RouteB;

    protected override SourceGetByIdRequest ItemRequest => new() { Id = "1" };

    protected override Uri ItemUrl => TestRegistry.Ad("1");

    protected override void AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null)
    {
        _pages.AnswerEveryRead(outcome, retryAfter);
    }
}
