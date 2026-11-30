using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Sources.Categories;
using WoW.Two.Sdk.Beta.Be.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Sources.Testing;

namespace Sources.Tests.Unit.Collection;

public sealed class SourceCollectionBrokerTests
{
    private readonly FakePageFetcher pages = new();

    private TestStaticBroker Broker => new(new StaticPageCollector(pages));

    [Fact]
    public async Task GetAll_ShouldWalkThePagesOfARouteThenTheNextRoute_WhenTheCursorFollows()
    {
        pages.Page(TestRegistry.RouteA, $"item {TestRegistry.Ad("1")}\nnext https://www.test.uz/a?page=2")
            .Page(new Uri("https://www.test.uz/a?page=2"), $"item {TestRegistry.Ad("2")}\nnext https://www.test.uz/a?page=2")
            .Page(TestRegistry.RouteB, $"item {TestRegistry.Ad("3")}");
        var request = new SourceGetAllRequest { Category = new SourceCategoryRef(TestRegistry.Key, CategoryLayer.Internal, "two-routes") };
        var seen = new List<string>();

        for (int page = 0; page < 5; page++)
        {
            var read = Value(await Broker.GetAllAsync(request));
            seen.AddRange(read.Items.Select(item => item.Url));
            if (read.Complete)
                break;
            request = request with { Cursor = read.Next };
        }

        seen.Should().Equal(TestRegistry.Ad("1").AbsoluteUri, TestRegistry.Ad("2").AbsoluteUri, TestRegistry.Ad("3").AbsoluteUri);
        pages.Requests.Select(request => request.Uri.AbsoluteUri).Should().Equal(
            TestRegistry.RouteA.AbsoluteUri, "https://www.test.uz/a?page=2", TestRegistry.RouteB.AbsoluteUri);
    }

    [Fact]
    public async Task GetAll_ShouldDropAdsOffTheRegistryHost_AndKeepTheReadersListingsOutOfTheItems()
    {
        pages.Page(TestRegistry.Catalog, $"item {TestRegistry.Ad("1")}\nitem https://elsewhere.uz/ad/9\nnext https://elsewhere.uz/catalog?page=2");

        var page = Value(await Broker.GetAllAsync(new SourceGetAllRequest { Url = TestRegistry.Catalog }));

        page.Items.Should().ContainSingle().Which.Url.Should().Be(TestRegistry.Ad("1").AbsoluteUri);
        page.Next.Should().BeNull();
        page.Complete.Should().BeTrue();
    }

    [Fact]
    public async Task GetAll_ShouldFailValidation_WhenTheUrlIsOffTheRegistryHost()
    {
        var error = Error(await Broker.GetAllAsync(new SourceGetAllRequest { Url = new Uri("https://elsewhere.uz/catalog") }));

        error.Type.Should().Be(AppErrorType.Validation);
        SourceCollectionErrors.Code(error).Should().Be(SourceCollectionErrors.InvalidRequestCode);
        pages.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task GetAll_ShouldFailValidation_WhenTheRegistryHasNoCategoryTree()
    {
        var request = new SourceGetAllRequest { Category = new SourceCategoryRef(TestRegistry.Key, CategoryLayer.External, "flats") };

        Error(await Broker.GetAllAsync(request)).Type.Should().Be(AppErrorType.Validation);
    }

    [Fact]
    public async Task GetById_ShouldFailWithRenderRequired_WhenThePageIsAJavaScriptShell()
    {
        pages.Page(TestRegistry.Ad("1"), "shell");

        var error = Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" }));

        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        SourceCollectionErrors.Code(error).Should().Be(SourceCollectionErrors.RenderRequiredCode);
        SourceCollectionErrors.Outcome(error).Should().Be(FetchOutcome.RenderRequired);
    }

    [Fact]
    public async Task GetById_ShouldFail_WhenNoReaderParsesThePage()
    {
        pages.Page(TestRegistry.Ad("1"), "bad");

        SourceCollectionErrors.Outcome(Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" })))
            .Should().Be(FetchOutcome.UnexpectedContent);
    }

    [Fact]
    public async Task GetById_ShouldCarryTheReadersReason_WhenTheReaderRefusesThePage()
    {
        pages.Page(TestRegistry.Ad("1"), "bad");

        Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" })).Message
            .Should().Be("The source document could not be parsed: bad page");
    }

    [Fact]
    public async Task GetById_ShouldReadByUrl_AndPlaceTheAdInNoCategoryByDefault()
    {
        pages.Page(TestRegistry.Ad("7"), "ad 7");

        var item = Value(await Broker.GetByIdAsync(new SourceGetByIdRequest { Url = TestRegistry.Ad("7") }));

        item.Capture.ExternalKey.Should().Be("7");
        item.ExternalCategory.Should().BeNull();
        item.Deal.Should().BeNull();
        item.Usage.Requests.Should().Be(1);
        pages.Requests.Should().ContainSingle().Which.HtmlPrefixPolicy.Should().BeNull();
    }

    private static T Value<T>(Result<T> result) where T : notnull
    {
        result.Should().BeOfType<Result<T>.Success>(result is Result<T>.Failure failure ? failure.Error.Message : string.Empty);
        return ((Result<T>.Success)result).Value;
    }

    private static AppError Error<T>(Result<T> result) where T : notnull
    {
        result.Should().BeOfType<Result<T>.Failure>();
        return ((Result<T>.Failure)result).Error;
    }
}
