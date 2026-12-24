using AwesomeAssertions;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Collection;

public sealed class SourceCollectionBrokerTests
{
    private readonly FakePageFetcher pages = new(SystemUtcClock.Instance);

    private TestStaticBroker Broker => new(new StaticPageCollector(pages));

    [Fact]
    public async Task GetAll_ShouldWalkThePagesOfARouteThenTheNextRoute_WhenTheCursorFollows()
    {
        pages.Page(TestRegistry.RouteA, $"item {TestRegistry.Ad("1")}\nnext https://www.test.uz/a?page=2")
            .Page(new Uri("https://www.test.uz/a?page=2"), $"item {TestRegistry.Ad("2")}\nnext https://www.test.uz/a?page=2")
            .Page(TestRegistry.RouteB, $"item {TestRegistry.Ad("3")}");
        SourceGetAllRequest request = new TestCategoryRequest { InternalCategory = TestInternalCategoryType.Housing };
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
        var broker = new UrlOnlyBroker(new StaticPageCollector(pages));

        var error = Error(await broker.GetAllAsync(new TestCategoryRequest { ExternalCategory = TestExternalCategoryType.Flats }));

        error.Type.Should().Be(AppErrorType.Validation);
        pages.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(TestExternalCategoryType.Flats, "https://www.test.uz/a/")]
    [InlineData(TestExternalCategoryType.Rooms, "https://www.test.uz/b/")]
    [InlineData(TestExternalCategoryType.Studios, "https://www.test.uz/b/")]
    public async Task GetAll_ShouldReadTheRoutesOfTheLiveMembersAnExternalCategoryStandsFor(TestExternalCategoryType category, string route)
    {
        pages.Page(new Uri(route), $"item {TestRegistry.Ad("1")}");

        var page = Value(await Broker.GetAllAsync(new TestCategoryRequest { ExternalCategory = category }));

        page.RequestUrl.AbsoluteUri.Should().Be(route);
        page.IsComplete.Should().BeTrue();
        pages.Requests.Select(sent => sent.Uri.AbsoluteUri).Should().Equal(route);
    }

    [Fact]
    public async Task GetAll_ShouldReadEveryLiveRouteAnInternalCategoryCovers_AndSkipItsRetiredOnes()
    {
        pages.Page(TestRegistry.RouteA, $"item {TestRegistry.Ad("1")}").Page(TestRegistry.RouteB, $"item {TestRegistry.Ad("2")}");

        var first = Value(await Broker.GetAllAsync(new TestCategoryRequest { InternalCategory = TestInternalCategoryType.Housing }));
        var second = Value(await Broker.GetAllAsync(new TestCategoryRequest { InternalCategory = TestInternalCategoryType.Housing, Cursor = first.Next }));

        first.RequestUrl.Should().Be(TestRegistry.RouteA);
        second.RequestUrl.Should().Be(TestRegistry.RouteB);
        second.Next.Should().BeNull();
    }

    [Fact]
    public async Task GetAll_ShouldReadNothing_WhenTheExternalCategoryIsRetiredWithNoLiveSuccessor()
    {
        var error = Error(await Broker.GetAllAsync(new TestCategoryRequest { ExternalCategory = TestExternalCategoryType.Lofts }));
        var inner = Error(await Broker.GetAllAsync(new TestCategoryRequest { InternalCategory = TestInternalCategoryType.Lofts }));

        error.Type.Should().Be(AppErrorType.Validation);
        error.Message.Should().Be($"{TestRegistry.Key} has no catalog route for this request.");
        inner.Message.Should().Be(error.Message, "an internal category whose routes are all retired reads nothing the same way");
        pages.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData((TestExternalCategoryType)99, null, "test_registry has no external category 99.")]
    [InlineData(null, (TestInternalCategoryType)99, "test_registry has no internal category 99.")]
    [InlineData(TestExternalCategoryType.Flats, TestInternalCategoryType.Housing, "A catalog read takes one category: ExternalCategory or InternalCategory, not both.")]
    public async Task GetAll_ShouldFailValidation_WhenTheMembersNameNoSingleCategory(
        TestExternalCategoryType? external, TestInternalCategoryType? inner, string message)
    {
        var error = Error(await Broker.GetAllAsync(new TestCategoryRequest { ExternalCategory = external, InternalCategory = inner }));

        error.Type.Should().Be(AppErrorType.Validation);
        error.Message.Should().Be(message);
        pages.Requests.Should().BeEmpty();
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
    public async Task GetById_ShouldCutALongReason_WithoutSplittingASurrogatePair()
    {
        pages.Page(TestRegistry.Ad("1"), "long");

        Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Id = "1" })).Message
            .Should().Be("The source document could not be parsed: " + new string('r', 299) + "…");
    }

    [Fact]
    public async Task GetById_ShouldReadByUrl_AndPlaceTheAdInNoCategoryByDefault()
    {
        pages.Page(TestRegistry.Ad("7"), "ad 7");

        var item = Value(await Broker.GetByIdAsync(new SourceGetByIdRequest { Url = TestRegistry.Ad("7") }));

        item.Capture.ExternalKey.Should().Be("7");
        item.Should().BeOfType<SourceCollectionItem>("a registry without categories places the ad in none");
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

    private sealed class UrlOnlyBroker(StaticPageCollector collector) : StaticSourceCollectionBroker(collector)
    {
        public override string SourceKey => TestRegistry.Key;

        protected override IReadOnlyList<ICaptureReader> Readers { get; } = [new LineReader()];

        protected override IReadOnlyCollection<string> Hosts => TestRegistry.Hosts;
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
