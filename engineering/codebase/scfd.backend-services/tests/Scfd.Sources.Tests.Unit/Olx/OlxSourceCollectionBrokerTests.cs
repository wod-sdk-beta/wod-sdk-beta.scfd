using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Testing;

namespace Scfd.Sources.Tests.Unit.Olx;

public sealed class OlxSourceCollectionBrokerTests
{
    private readonly FakePageFetcher pages = new FakePageFetcher()
        .Page(OlxPages.SaleInTashkent, OlxPages.Catalog)
        .Page(OlxPages.Sale, OlxPages.Catalog);

    private readonly OlxSourceCollectionBroker broker;

    public OlxSourceCollectionBrokerTests() =>
        broker = new OlxSourceCollectionBroker(new StaticPageCollector(pages), new OlxCaptureReader());

    [Theory]
    [InlineData("tashkent", "https://www.olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/?search%5Border%5D=created_at%3Adesc")]
    [InlineData(null, "https://www.olx.uz/nedvizhimost/kvartiry/prodazha/?search%5Border%5D=created_at%3Adesc")]
    public async Task GetAll_ShouldReadTheCategoryNewestFirst(string? region, string route)
    {
        var page = Value(await broker.GetAllAsync(new OlxGetAllRequest { Category = OlxExternalCategories.RealEstate.Apartments.Sale, Region = region }));

        page.RequestUrl.AbsoluteUri.Should().Be(route);
        page.Items.Select(item => item.ExternalKey).Should().Equal("Ab12", "Cd34");
        var sent = pages.Requests.Should().ContainSingle().Which;
        sent.Uri.AbsoluteUri.Should().Be(route);
        sent.MinDelay.Should().Be(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task GetAll_ShouldReadTheSavedUrlAsItIs()
    {
        var url = new Uri("https://olx.uz/oz/nedvizhimost/kvartiry/?q=studio");
        pages.Page(url, OlxPages.Catalog);

        var page = Value(await broker.GetAllAsync(new OlxGetAllRequest { Url = url }));

        page.Items.Should().HaveCount(2);
        pages.Requests.Should().ContainSingle().Which.Uri.Should().Be(url);
    }

    [Theory]
    [InlineData("tashkent", null, false)]
    [InlineData(null, "studio", false)]
    [InlineData(null, null, true)]
    public async Task GetAll_ShouldFailValidation_WhenAFilterIsSetBesideAUrl(string? region, string? query, bool deal)
    {
        var request = new OlxGetAllRequest { Url = OlxPages.Sale, Region = region, Query = query, Deals = deal ? [CategoryDealType.Sale] : [] };

        ShouldBeRefused(await broker.GetAllAsync(request));
    }

    [Theory]
    [InlineData(null, "studio", false)]
    [InlineData(null, null, true)]
    [InlineData("", null, false)]
    [InlineData("Tashkent", null, false)]
    [InlineData("tashkent/", null, false)]
    [InlineData("tash kent", null, false)]
    [InlineData("-tashkent", null, false)]
    [InlineData("tashkent\n", null, false)]
    public async Task GetAll_ShouldFailValidation_WhenACategoryFilterCannotBeServed(string? region, string? query, bool deal)
    {
        var request = new OlxGetAllRequest
        {
            Category = OlxExternalCategories.RealEstate.Apartments.Sale, Region = region, Query = query, Deals = deal ? [CategoryDealType.Sale] : [],
        };

        ShouldBeRefused(await broker.GetAllAsync(request));
    }

    [Theory]
    [InlineData(CategoryLayerType.Internal, "real-estate", "OLX has no internal categories yet.")]
    [InlineData(CategoryLayerType.External, "real-estate/castles", "OLX has no category real-estate/castles.")]
    public async Task GetAll_ShouldFailValidation_WhenTheCategoryIsNotOneOfOlxsTree(CategoryLayerType layer, string key, string message)
    {
        var request = new OlxGetAllRequest { Category = new PostSourceCategoryRef("olx_uz_website", layer, key) };

        ShouldBeRefused(await broker.GetAllAsync(request)).Message.Should().Be(message);
    }

    [Fact]
    public async Task GetById_ShouldFailValidation_WhenTheAdIsNamedById()
    {
        ShouldBeRefused(await broker.GetByIdAsync(new SourceGetByIdRequest { Id = "Ab12" }));
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/prodazha/", "real-estate/apartments/sale")]
    [InlineData("/nedvizhimost/kvartiry/prodazha/tashkent/", "real-estate/apartments/sale")]
    [InlineData("/oz/nedvizhimost/kvartiry/prodazha/tashkent/", "real-estate/apartments/sale")]
    [InlineData("/ru/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", "real-estate/apartments/long-term-rent")]
    [InlineData(null, null)]
    public async Task GetById_ShouldPlaceTheAdInTheCategoryItsPagePublishes(string? published, string? key)
    {
        pages.Page(OlxPages.Ad, OlxPages.AdPage(published));

        var item = Value(await broker.GetByIdAsync(new SourceGetByIdRequest { Url = OlxPages.Ad }));

        item.Capture.ExternalKey.Should().Be("Ab12");
        item.ExternalCategory.Should().Be(key is null ? null : new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.External, key));
        item.InternalCategory.Should().BeNull();
        item.DealType.Should().BeNull();
    }

    [Fact]
    public async Task GetById_ShouldLeaveTheAdUnplaced_WhenItsPagePublishesNoRealEstateCategory()
    {
        pages.Page(OlxPages.Ad, OlxPages.AdPage("/elektronika/telefony/"));

        var item = Value(await broker.GetByIdAsync(new SourceGetByIdRequest { Url = OlxPages.Ad }));

        item.ExternalCategory.Should().BeNull();
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", false, true, "images")]
    [InlineData("/oz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/", true, false, "price")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/toshkent-oblast/", false, false, "images and price")]
    public async Task GetById_ShouldFailTheParse_WhenTheAdMissesAFieldItsCategoryAlwaysCarries(
        string published, bool photo, bool price, string missing)
    {
        pages.Page(OlxPages.Ad, OlxPages.AdPage(published, photo, price));

        var result = await broker.GetByIdAsync(new SourceGetByIdRequest { Url = OlxPages.Ad });

        var error = result.Should().BeOfType<Result<SourceCollectionItem>.Failure>().Which.Error;
        SourceCollectionErrors.Outcome(error).Should().Be(FetchOutcomeType.UnexpectedContent);
        error.Message.Should().Contain($"The parse missed {missing}, which this source always has.");
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/toshkent-oblast/")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/tashkent/")]
    [InlineData("/nedvizhimost/kvartiry/prodazha/")]
    public async Task GetById_ShouldReadAnAdWithNoPhotoOrPrice_WhenItsCategoryIsNotListed(string published)
    {
        pages.Page(OlxPages.Ad, OlxPages.AdPage(published, photo: false, price: false));

        var item = Value(await broker.GetByIdAsync(new SourceGetByIdRequest { Url = OlxPages.Ad }));

        item.Capture.Warnings.Should().Contain(["photos_not_extracted", "price_not_extracted"]);
    }

    [Theory]
    [InlineData("<div data-testid='ad-inactive'></div>")]
    [InlineData("<h1>Объявление больше недоступно</h1>")]
    public async Task GetById_ShouldReportGone_WhenA200PageSaysTheAdWasRemoved(string body)
    {
        pages.Page(OlxPages.Ad, "<html lang='ru'>" + body + "</html>");

        var result = await broker.GetByIdAsync(new SourceGetByIdRequest { Url = OlxPages.Ad });

        var error = result.Should().BeOfType<Result<SourceCollectionItem>.Failure>().Which.Error;
        error.Type.Should().Be(AppErrorType.NotFound);
        SourceCollectionErrors.Outcome(error).Should().Be(FetchOutcomeType.Gone);
    }

    [Fact]
    public async Task GetById_ShouldReportUnexpectedContent_WhenA200PageIsNotRecognized()
    {
        pages.Page(OlxPages.Ad, "<html lang='ru'><h1>Something else</h1></html>");

        var result = await broker.GetByIdAsync(new SourceGetByIdRequest { Url = OlxPages.Ad });

        var error = result.Should().BeOfType<Result<SourceCollectionItem>.Failure>().Which.Error;
        SourceCollectionErrors.Outcome(error).Should().Be(FetchOutcomeType.UnexpectedContent);
    }

    [Fact]
    public async Task AddOlxSourceCollectionBroker_ShouldResolveTheTypedInterfaceToTheKeyedInstance_AndAddOlxsDetector()
    {
        var services = new ServiceCollection();
        services.AddSourceCollection().AddOlxSourceCollectionBroker();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        provider.GetRequiredService<ISourceCollectionBroker<OlxGetAllRequest>>()
            .Should().BeOfType<OlxSourceCollectionBroker>()
            .And.BeSameAs(provider.GetRequiredKeyedService<ISourceCollectionBroker>("olx_uz_website"));
        var verdict = provider.GetRequiredService<IChallengeDetector>().Detect(new ChallengeProbe
        {
            RequestUri = OlxPages.Ad, FinalUri = OlxPages.Ad, StatusCode = 200, ContentType = "text/html", Body = "<title>Access denied</title>",
        });
        verdict!.DetectorKey.Should().Be("olx_uz_website");
    }

    private AppError ShouldBeRefused<T>(Result<T> result) where T : notnull
    {
        var error = result.Should().BeOfType<Result<T>.Failure>().Which.Error;
        error.Type.Should().Be(AppErrorType.Validation);
        SourceCollectionErrors.Code(error).Should().Be(SourceCollectionErrors.InvalidRequestCode);
        pages.Requests.Should().BeEmpty("a refused request sends nothing");
        return error;
    }

    private static T Value<T>(Result<T> result) where T : notnull => result.Should().BeOfType<Result<T>.Success>().Which.Value;
}
