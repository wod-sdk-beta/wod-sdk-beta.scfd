using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Olx;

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
        var page = Value(await broker.GetAllAsync(new OlxGetAllRequest { Category = OlxExternalCategoryType.RealEstateApartmentsSale.ToRef(), Region = region }));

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
    [InlineData("tashkent", null)]
    [InlineData(null, "studio")]
    public async Task GetAll_ShouldFailValidation_WhenAFilterIsSetBesideAUrl(string? region, string? query)
    {
        var request = new OlxGetAllRequest { Url = OlxPages.Sale, Region = region, Query = query };

        ShouldBeRefused(await broker.GetAllAsync(request));
    }

    [Theory]
    [InlineData(null, "studio")]
    [InlineData("", null)]
    [InlineData("Tashkent", null)]
    [InlineData("tashkent/", null)]
    [InlineData("tash kent", null)]
    [InlineData("-tashkent", null)]
    [InlineData("tashkent\n", null)]
    public async Task GetAll_ShouldFailValidation_WhenACategoryFilterCannotBeServed(string? region, string? query)
    {
        var request = new OlxGetAllRequest
        {
            Category = OlxExternalCategoryType.RealEstateApartmentsSale.ToRef(), Region = region, Query = query,
        };

        ShouldBeRefused(await broker.GetAllAsync(request));
    }

    [Theory]
    [InlineData(ContentSourceCategoryLayerType.Internal, "real-estate", "OLX has no internal category real-estate.")]
    [InlineData(ContentSourceCategoryLayerType.External, "real-estate/castles", "OLX has no external category real-estate/castles.")]
    [InlineData(ContentSourceCategoryLayerType.External, "RealEstateCastles", "OLX has no external category RealEstateCastles.")]
    [InlineData(ContentSourceCategoryLayerType.Internal, "realestateapartments", "OLX has no internal category realestateapartments.")]
    [InlineData(ContentSourceCategoryLayerType.External, "OtherBarter", "OLX has no external category OtherBarter.")]
    [InlineData(ContentSourceCategoryLayerType.Internal, "RealEstate,Transport", "OLX has no internal category RealEstate,Transport.")]
    [InlineData(ContentSourceCategoryLayerType.Internal, "1", "OLX has no internal category 1.")]
    [InlineData(ContentSourceCategoryLayerType.External, "RealEstateApartmentsSale ", "OLX has no external category RealEstateApartmentsSale .")]
    public async Task GetAll_ShouldFailValidation_WhenTheCategoryIsNotAMemberOfTheLayersEnum(ContentSourceCategoryLayerType layer, string key, string message)
    {
        var request = new OlxGetAllRequest { Category = new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), layer, key) };

        ShouldBeRefused(await broker.GetAllAsync(request)).Message.Should().Be(message);
    }

    [Fact]
    public async Task GetAll_ShouldReadAnInternalCategoryByEveryRouteOfTheOlxCategoriesItCovers()
    {
        var routes = new[]
        {
            "kvartiry/arenda-dolgosrochnaya", "kvartiry/prodazha", "kvartiry/obmen", "posutochno_pochasovo/kvartira",
        }.Select(route => new Uri($"https://www.olx.uz/nedvizhimost/{route}/?search%5Border%5D=created_at%3Adesc")).ToList();
        foreach (var route in routes)
            pages.Page(route, OlxPages.Catalog);
        var request = new OlxGetAllRequest { Category = OlxInternalCategoryType.RealEstateApartments.ToRef() };

        var read = new List<Uri>();
        string? cursor = null;
        do
        {
            var page = Value(await broker.GetAllAsync(request with { Cursor = cursor }));
            read.Add(page.RequestUrl);
            cursor = page.Next;
        }
        while (cursor is not null);

        read.Should().Equal(routes);
        pages.Requests.Select(sent => sent.Uri).Should().Equal(routes);
    }

    [Fact]
    public async Task GetAll_ShouldAddTheRegionToTheRoutesOfAnInternalCategory()
    {
        var page = Value(await broker.GetAllAsync(new OlxGetAllRequest
        {
            Category = OlxInternalCategoryType.RealEstateApartmentsSale.ToRef(), Region = "tashkent",
        }));

        page.RequestUrl.Should().Be(OlxPages.SaleInTashkent);
    }

    [Fact]
    public async Task GetAll_ShouldAcceptTheRefOfEveryExternalCategory_AndReadItsRoute()
    {
        foreach (var member in Enum.GetValues<OlxExternalCategoryType>())
        {
            var fetched = new FakePageFetcher();
            var olx = new OlxSourceCollectionBroker(new StaticPageCollector(fetched), new OlxCaptureReader());

            var result = await olx.GetAllAsync(new OlxGetAllRequest { Category = member.ToRef() });

            fetched.Requests.Should().ContainSingle(member.ToString()).Which.Uri.AbsoluteUri.Should().Be(
                "https://www.olx.uz" + OlxCategories.Current.RouteOf(member) + "?search%5Border%5D=created_at%3Adesc");
            if (result is Result<SourceCollectionPage>.Failure failure)
                failure.Error.Type.Should().NotBe(AppErrorType.Validation, member.ToString());
        }
    }

    [Fact]
    public async Task GetAll_ShouldAcceptTheRefOfEveryInternalCategory_AndReadItsFirstRoute()
    {
        foreach (var member in Enum.GetValues<OlxInternalCategoryType>())
        {
            var fetched = new FakePageFetcher();
            var olx = new OlxSourceCollectionBroker(new StaticPageCollector(fetched), new OlxCaptureReader());

            var result = await olx.GetAllAsync(new OlxGetAllRequest { Category = member.ToRef() });

            fetched.Requests.Should().ContainSingle(member.ToString()).Which.Uri.AbsoluteUri.Should().Be(
                "https://www.olx.uz" + OlxCategories.Current.RoutesFor(member)[0] + "?search%5Border%5D=created_at%3Adesc");
            if (result is Result<SourceCollectionPage>.Failure failure)
                failure.Error.Type.Should().NotBe(AppErrorType.Validation, member.ToString());
        }
    }

    [Fact]
    public async Task GetById_ShouldFailValidation_WhenTheAdIsNamedById()
    {
        ShouldBeRefused(await broker.GetByIdAsync(new SourceGetByIdRequest { Id = "Ab12" }));
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/prodazha/", "RealEstateApartmentsSale", "RealEstateApartmentsSale")]
    [InlineData("/nedvizhimost/kvartiry/prodazha/tashkent/", "RealEstateApartmentsSale", "RealEstateApartmentsSale")]
    [InlineData("/oz/nedvizhimost/kvartiry/prodazha/tashkent/", "RealEstateApartmentsSale", "RealEstateApartmentsSale")]
    [InlineData("/ru/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", "RealEstateApartmentsLongTermRent", "RealEstateApartmentsRental")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/tashkent/", "RealEstateApartmentsLongTermRentRooms", "RealEstateApartmentsRental")]
    [InlineData("/nedvizhimost/kvartiry/", "RealEstateApartments", null)]
    [InlineData(null, null, null)]
    public async Task GetById_ShouldPlaceTheAdInTheCategoriesItsPagePublishes(string? published, string? external, string? inner)
    {
        pages.Page(OlxPages.Ad, OlxPages.AdPage(published));

        var item = Value(await broker.GetByIdAsync(new SourceGetByIdRequest { Url = OlxPages.Ad }));

        item.Capture.ExternalKey.Should().Be("Ab12");
        item.ExternalCategory.Should().Be(external is null ? null : new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.External, external));
        item.InternalCategory.Should().Be(inner is null ? null : new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.Internal, inner));
    }

    [Fact]
    public async Task GetById_ShouldLeaveTheAdUnplaced_WhenItsPagePublishesNoRealEstateCategory()
    {
        pages.Page(OlxPages.Ad, OlxPages.AdPage("/elektronika/telefony/"));

        var item = Value(await broker.GetByIdAsync(new SourceGetByIdRequest { Url = OlxPages.Ad }));

        item.ExternalCategory.Should().BeNull();
        item.InternalCategory.Should().BeNull();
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
