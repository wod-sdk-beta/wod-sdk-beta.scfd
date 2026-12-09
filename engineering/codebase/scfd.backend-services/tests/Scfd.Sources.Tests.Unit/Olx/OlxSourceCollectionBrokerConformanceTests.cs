using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Testing;

namespace Scfd.Sources.Tests.Unit.Olx;

/// <summary>Runs the broker conformance suite over OLX's broker, its real reader and the fake fetcher.</summary>
public sealed class OlxSourceCollectionBrokerConformanceTests : SourceCollectionBrokerConformance
{
    private readonly FakePageFetcher pages = new FakePageFetcher()
        .Page(OlxPages.SaleInTashkent, OlxPages.Catalog)
        .Page(OlxPages.Ad, OlxPages.AdPage());

    public OlxSourceCollectionBrokerConformanceTests() =>
        Broker = new OlxSourceCollectionBroker(new StaticPageCollector(pages), new OlxCaptureReader());

    protected override ISourceCollectionBroker Broker { get; }

    protected override SourceGetAllRequest CatalogRequest => new OlxGetAllRequest
    {
        Category = OlxExternalCategoryType.RealEstateApartmentsSale.ToRef(), Region = "tashkent",
    };

    protected override SourceGetByIdRequest ItemRequest => new() { Url = OlxPages.Ad };

    protected override Uri ItemUrl => OlxPages.Ad;

    protected override void AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null) => pages.AnswerEveryRead(outcome, retryAfter);
}
