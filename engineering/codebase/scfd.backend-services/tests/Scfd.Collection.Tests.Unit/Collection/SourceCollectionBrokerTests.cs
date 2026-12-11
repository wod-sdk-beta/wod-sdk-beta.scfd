using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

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
        var request = new SourceGetAllRequest { Category = new ContentSourceCategoryRefModel(new ContentSourceKey(TestRegistry.Key), ContentSourceCategoryLayerType.Internal, "two-routes") };
        var seen = new List<string>();

        for (int page = 0; page < 5; page++)
        {
            var read = Value(await Broker.GetAllAsync(request));
            seen.AddRange(read.Items.Select(item => item.Url));
            if (read.IsComplete)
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
        page.IsComplete.Should().BeTrue();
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
        var request = new SourceGetAllRequest { Category = new ContentSourceCategoryRefModel(new ContentSourceKey(TestRegistry.Key), ContentSourceCategoryLayerType.External, "flats") };

        Error(await Broker.GetAllAsync(request)).Type.Should().Be(AppErrorType.Validation);
    }

    [Fact]
    public async Task GetById_ShouldFailWithRenderRequired_WhenThePageIsAJavaScriptShell()
    {
        pages.Page(TestRegistry.Ad("1"), "shell");

        var error = Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" }));

        error.Type.Should().Be(AppErrorType.ExternalUnavailable);
        SourceCollectionErrors.Code(error).Should().Be(SourceCollectionErrors.RenderRequiredCode);
        SourceCollectionErrors.Outcome(error).Should().Be(FetchOutcomeType.RenderRequired);
    }

    [Fact]
    public async Task GetById_ShouldFail_WhenNoReaderParsesThePage()
    {
        pages.Page(TestRegistry.Ad("1"), "bad");

        SourceCollectionErrors.Outcome(Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" })))
            .Should().Be(FetchOutcomeType.UnexpectedContent);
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
        item.ResourceUsage.Requests.Should().Be(1);
        pages.Requests.Should().ContainSingle().Which.HtmlPrefixPolicy.Should().BeNull();
    }

    [Fact]
    public async Task Failure_ShouldCarryTheChallengeWaitAndEvidence_WhenTheHostChallengesEitherRead()
    {
        var answered = new Uri("https://www.test.uz/check");
        var broker = new TestStaticBroker(new StaticPageCollector(new AnsweringFetcher(new FetchResponse
        {
            OutcomeType = FetchOutcomeType.Challenge, ChallengeType = ChallengeType.CaptchaTurnstile, RetryAfter = TimeSpan.FromMinutes(2),
            Message = "A check stood in the way.",
            Document = new FetchedDocument
            {
                RequestUrl = TestRegistry.Catalog, FinalUrl = answered, StatusCode = 403, Body = ReadOnlyMemory<byte>.Empty,
                FetchedAtUtc = DateTimeOffset.UnixEpoch,
            },
        })));
        var expected = new SourceFailure
        {
            OutcomeType = FetchOutcomeType.Challenge, ChallengeType = ChallengeType.CaptchaTurnstile, RetryAfter = TimeSpan.FromMinutes(2),
            Evidence = new SourceFailureEvidence { HttpStatus = 403, FinalUrl = answered, Message = "A check stood in the way." },
        };

        var catalog = Error(await broker.GetAllAsync(new SourceGetAllRequest { Url = TestRegistry.Catalog }));
        var ad = Error(await broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" }));

        SourceCollectionErrors.Failure(catalog).Should().Be(expected);
        SourceCollectionErrors.Failure(ad).Should().Be(expected);
        expected.GroupType.Should().Be(SourceFailureGroupType.Blocker);
    }

    [Fact]
    public async Task Failure_ShouldCarryTheStatusAndUrlOfTheAnswer_WhenThePageAnswersAnErrorStatus()
    {
        pages.Page(TestRegistry.Ad("1"), "down", statusCode: 500);

        var failure = SourceCollectionErrors.Failure(Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" })));

        failure.Should().Be(new SourceFailure
        {
            OutcomeType = FetchOutcomeType.HttpError,
            Evidence = new SourceFailureEvidence { HttpStatus = 500, FinalUrl = TestRegistry.Ad("1") },
        });
        failure!.GroupType.Should().Be(SourceFailureGroupType.Network);
    }

    [Fact]
    public async Task Failure_ShouldCarryTheEvidenceOfThePage_WhenItHoldsNoAd()
    {
        pages.Page(TestRegistry.Ad("1"), $"item {TestRegistry.Ad("2")}");

        var failure = SourceCollectionErrors.Failure(Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" })));

        failure.Should().Be(new SourceFailure
        {
            OutcomeType = FetchOutcomeType.Unrecognized,
            Evidence = new SourceFailureEvidence
            {
                HttpStatus = 200, FinalUrl = TestRegistry.Ad("1"), Message = "The page holds no ad the reader recognized.",
            },
        });
    }

    [Fact]
    public async Task Failure_ShouldBeNone_WhenTheRequestFailsValidation()
    {
        SourceCollectionErrors.Failure(Error(await Broker.GetAllAsync(new SourceGetAllRequest()))).Should().BeNull();
        SourceCollectionErrors.Failure(Error(await Broker.GetByIdAsync(new SourceGetByIdRequest()))).Should().BeNull();
    }

    private sealed class AnsweringFetcher(FetchResponse response) : IPageFetcher
    {
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default) => Task.FromResult(response);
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
