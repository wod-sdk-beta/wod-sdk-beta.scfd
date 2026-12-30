using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

/// <summary>The conformance suite every registry's <see cref="ISourceCollectionBroker"/> passes.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/sources/Collection.Testing/README.md</c>.</remarks>
public abstract class SourceCollectionBrokerConformance
{
    /// <summary>Gets the broker under test.</summary>
    protected abstract ISourceCollectionBroker Broker { get; }

    /// <summary>Gets a catalog request the fixtures answer with at least one ad.</summary>
    protected abstract SourceGetAllRequest CatalogRequest { get; }

    /// <summary>Gets an ad request the fixtures answer.</summary>
    protected abstract SourceGetByIdRequest ItemRequest { get; }

    /// <summary>Gets the URL of the ad the fixtures answer.</summary>
    protected abstract Uri ItemUrl { get; }

    /// <summary>Gets a catalog request for a retired external category that has a live successor.</summary>
    /// <remarks>Null when no category was retired with a successor; the case then checks nothing.</remarks>
    protected virtual SourceGetAllRequest? RetiredCategoryRequest => null;

    /// <summary>Gets the first catalog page of the successor's route, which the fixtures answer with at least one ad.</summary>
    protected virtual Uri? RetiredCategorySuccessorPage => null;

    /// <summary>Makes every later read of the broker answer one outcome.</summary>
    /// <param name="outcome">The outcome to answer: gone, robots-disallowed, rate-limited or an HTTP error.</param>
    /// <param name="retryAfter">The host's wait, for a rate limit.</param>
    protected abstract void AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null);

    /// <summary>The key is a valid content source key and the mode is defined.</summary>
    [Fact]
    public void Broker_ShouldNameAContentSourceKeyAndADefinedMode()
    {
        StringKeys.IsValid<ContentSourceKey>(Broker.SourceKey).Should().BeTrue($"'{Broker.SourceKey}' is the DI key");
        Enum.IsDefined(Broker.ModeType).Should().BeTrue();
    }

    /// <summary>A catalog page lists absolute ads, and its cursor and completeness agree.</summary>
    [Fact]
    public async Task GetAll_ShouldListAds_WhenTheFixtureAnswers()
    {
        var page = Value(await Broker.GetAllAsync(CatalogRequest));

        page.Items.Should().NotBeEmpty();
        page.Items.Should().OnlyContain(item => Uri.IsWellFormedUriString(item.Url, UriKind.Absolute) && !item.IsListing);
        page.IsComplete.Should().Be(page.Next is null);
        page.ResourceUsage.Should().NotBeNull();
    }

    /// <summary>A catalog request without a category or URL fails validation.</summary>
    [Fact]
    public async Task GetAll_ShouldFailValidation_WhenNeitherCategoryNorUrlIsSet()
    {
        Error(await Broker.GetAllAsync(new SourceGetAllRequest())).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A catalog request with both a category and a URL fails validation.</summary>
    [Fact]
    public async Task GetAll_ShouldFailValidation_WhenBothCategoryAndUrlAreSet()
    {
        var request = new SourceGetAllRequest<ForeignCategoryType, ForeignCategoryType>
        {
            ExternalCategory = ForeignCategoryType.RealEstate, Url = new Uri("https://example.invalid/"),
        };

        Error(await Broker.GetAllAsync(request)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A category of another registry fails validation.</summary>
    [Fact]
    public async Task GetAll_ShouldFailValidation_WhenTheCategoryBelongsToAnotherRegistry()
    {
        var request = new SourceGetAllRequest<ForeignCategoryType, ForeignCategoryType> { InternalCategory = ForeignCategoryType.RealEstate };

        Error(await Broker.GetAllAsync(request)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A retired category reads its live successor's route, not its own dead one.</summary>
    [Fact]
    public async Task GetAll_ShouldReadTheSuccessorsRoute_WhenTheCategoryIsRetired()
    {
        if (RetiredCategoryRequest is not { } request || RetiredCategorySuccessorPage is not { } successor)
            return;

        var page = Value(await Broker.GetAllAsync(request));

        page.RequestUrl.Should().Be(successor);
        page.Items.Should().NotBeEmpty();
    }

    /// <summary>A cursor the broker did not give out fails validation.</summary>
    [Fact]
    public async Task GetAll_ShouldFailValidation_WhenTheCursorIsForeign()
    {
        Error(await Broker.GetAllAsync(CatalogRequest with { Cursor = "not-a-cursor" })).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>An ad reads back as a capture.</summary>
    [Fact]
    public async Task GetById_ShouldReadTheAd_WhenTheFixtureAnswers()
    {
        var item = Value(await Broker.GetByIdAsync(ItemRequest));

        item.Capture.ExternalKey.Should().NotBeNullOrWhiteSpace();
        Uri.IsWellFormedUriString(item.Capture.Url, UriKind.Absolute).Should().BeTrue();
        item.ResourceUsage.Should().NotBeNull();
    }

    /// <summary>An ad request without an id or URL, or with both, fails validation.</summary>
    /// <param name="id">Whether the request names an id.</param>
    /// <param name="url">Whether the request names a URL.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task GetById_ShouldFailValidation_WhenNotExactlyOneOfIdAndUrlIsSet(bool id, bool url)
    {
        var request = new SourceGetByIdRequest { Id = id ? "1" : null, Url = url ? new Uri("https://example.invalid/ad/1") : null };

        Error(await Broker.GetByIdAsync(request)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A refused or failed read maps to an error type, with a typed <see cref="SourceFailure"/>.</summary>
    /// <param name="outcome">The outcome every read answers.</param>
    /// <param name="type">The error type it maps to.</param>
    /// <param name="group">The group of the typed failure.</param>
    [Theory]
    [InlineData(FetchOutcomeType.Gone, AppErrorType.NotFound, SourceFailureGroupType.Content)]
    [InlineData(FetchOutcomeType.RobotsDisallowed, AppErrorType.Forbidden, SourceFailureGroupType.Blocker)]
    [InlineData(FetchOutcomeType.RateLimited, AppErrorType.ExternalUnavailable, SourceFailureGroupType.Blocker)]
    [InlineData(FetchOutcomeType.HttpError, AppErrorType.ExternalUnavailable, SourceFailureGroupType.Network)]
    public async Task GetById_ShouldMapTheOutcome_WhenTheHostRefusesOrFails(
        FetchOutcomeType outcome,
        AppErrorType type,
        SourceFailureGroupType group)
    {
        AnswerEveryRead(outcome, outcome == FetchOutcomeType.RateLimited ? TimeSpan.FromMinutes(2) : null);

        var error = Error(await Broker.GetByIdAsync(ItemRequest));

        error.Type.Should().Be(type);
        var failure = SourceCollectionErrors.Failure(error);
        failure.Should().NotBeNull();
        failure!.OutcomeType.Should().Be(outcome);
        failure.GroupType.Should().Be(group);
        if (outcome == FetchOutcomeType.RateLimited)
            failure.RetryAfter.Should().BeGreaterThan(TimeSpan.Zero);
    }

    /// <summary>A gone ad named by its URL is not found, as one named by its id is.</summary>
    [Fact]
    public async Task GetById_ShouldFailNotFound_WhenTheAdNamedByUrlIsGone()
    {
        AnswerEveryRead(FetchOutcomeType.Gone);

        var error = Error(await Broker.GetByIdAsync(new SourceGetByIdRequest { Url = ItemUrl }));

        error.Type.Should().Be(AppErrorType.NotFound);
        SourceCollectionErrors.Outcome(error).Should().Be(FetchOutcomeType.Gone);
    }

    /// <summary>Refers to a category of a registry no broker under test reads.</summary>
    private enum ForeignCategoryType
    {
        /// <summary>A category any registry might name.</summary>
        RealEstate,
    }

    /// <summary>Reads a success.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="result">The result.</param>
    /// <returns>The value.</returns>
    protected static T Value<T>(Result<T> result) where T : notnull
    {
        result.Should().BeOfType<Result<T>.Success>(result is Result<T>.Failure failure ? failure.Error.Message : string.Empty);
        return ((Result<T>.Success)result).Value;
    }

    /// <summary>Reads a failure.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="result">The result.</param>
    /// <returns>The error.</returns>
    protected static AppError Error<T>(Result<T> result) where T : notnull
    {
        result.Should().BeOfType<Result<T>.Failure>();
        return ((Result<T>.Failure)result).Error;
    }
}
