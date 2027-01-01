using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Olx;

/// <summary>Runs the broker conformance suite over OLX's broker, its real reader and the fake fetcher.</summary>
public sealed class OlxSourceCollectionBrokerConformanceTests : SourceCollectionBrokerConformance
{
    private readonly FakePageFetcher _pages = new FakePageFetcher(SystemUtcClock.Instance)
        .Page(OlxPages.SaleInTashkent, OlxPages.Catalog)
        .Page(OlxPages.Ad, OlxPages.AdPage());

    public OlxSourceCollectionBrokerConformanceTests()
    {
        Broker = new OlxSourceCollectionBroker(new StaticPageCollector(_pages), new OlxCaptureReader());
    }

    protected override ISourceCollectionBroker Broker { get; }

    protected override SourceGetAllRequest CatalogRequest => new OlxGetAllRequest
    {
        ExternalCategory = OlxExternalCategoryType.RealEstateApartmentsSale, Region = "tashkent",
    };

    protected override SourceGetByIdRequest ItemRequest => new() { Url = OlxPages.Ad };

    protected override Uri ItemUrl => OlxPages.Ad;

    protected override void AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null)
    {
        _pages.AnswerEveryRead(outcome, retryAfter);
    }
}
