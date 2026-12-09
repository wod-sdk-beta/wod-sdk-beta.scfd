using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using Xunit;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Testing;

/// <summary>The conformance suite of <see cref="ISourceCollectionBroker"/>: one set of rules every registry broker passes.</summary>
/// <remarks>Derive a test class per broker over fixtures (<see cref="FakePageFetcher"/> for a static broker, a gate and
/// <see cref="FakeBrowserRenderer"/> for a rendered one). xUnit makes a new instance per case, so build the fakes per
/// instance; <see cref="AnswerEveryRead"/> then changes only the case that calls it.</remarks>
public abstract partial class SourceCollectionBrokerConformance
{
    /// <summary>Gets the broker under test.</summary>
    protected abstract ISourceCollectionBroker Broker { get; }

    /// <summary>Gets a catalog request the fixtures answer with at least one ad.</summary>
    protected abstract SourceGetAllRequest CatalogRequest { get; }

    /// <summary>Gets an ad request the fixtures answer.</summary>
    protected abstract SourceGetByIdRequest ItemRequest { get; }

    /// <summary>Gets the URL of the ad the fixtures answer.</summary>
    protected abstract Uri ItemUrl { get; }

    /// <summary>Makes every later read of the broker answer one outcome.</summary>
    /// <param name="outcome">The outcome, one of <see cref="FetchOutcomeType.Gone"/>, <see cref="FetchOutcomeType.RobotsDisallowed"/>,
    /// <see cref="FetchOutcomeType.RateLimited"/> or <see cref="FetchOutcomeType.HttpError"/>.</param>
    /// <param name="retryAfter">The host's wait, for a rate limit.</param>
    protected abstract void AnswerEveryRead(FetchOutcomeType outcome, TimeSpan? retryAfter = null);

    /// <summary>The key is a post source key (lowercase snake_case within the key length) and the mode is defined.</summary>
    [Fact]
    public void Broker_ShouldNameAPostSourceKeyAndADefinedMode()
    {
        PostSourceKey().IsMatch(Broker.SourceKey).Should().BeTrue($"'{Broker.SourceKey}' is the DI key");
        Broker.SourceKey.Length.Should().BeLessThanOrEqualTo(PostSourceSpecConstants.MaxKeyLength);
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
        var request = new SourceGetAllRequest
        {
            Category = new PostSourceCategoryRef(Broker.SourceKey, CategoryLayerType.External, "any"), Url = new Uri("https://example.invalid/"),
        };

        Error(await Broker.GetAllAsync(request)).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A category of another registry fails validation.</summary>
    [Fact]
    public async Task GetAll_ShouldFailValidation_WhenTheCategoryBelongsToAnotherRegistry()
    {
        var request = new SourceGetAllRequest { Category = new PostSourceCategoryRef("another-registry", CategoryLayerType.Internal, "real-estate") };

        Error(await Broker.GetAllAsync(request)).Type.Should().Be(AppErrorType.Validation);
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

    /// <summary>A refused or failed read maps to the kernel error type, with a typed <see cref="SourceFailure"/>.</summary>
    /// <param name="outcome">The outcome every read answers.</param>
    /// <param name="type">The error type it maps to.</param>
    /// <param name="group">The group of the typed failure.</param>
    [Theory]
    [InlineData(FetchOutcomeType.Gone, AppErrorType.NotFound, SourceFailureGroupType.Content)]
    [InlineData(FetchOutcomeType.RobotsDisallowed, AppErrorType.Forbidden, SourceFailureGroupType.Blocker)]
    [InlineData(FetchOutcomeType.RateLimited, AppErrorType.ExternalUnavailable, SourceFailureGroupType.Blocker)]
    [InlineData(FetchOutcomeType.HttpError, AppErrorType.ExternalUnavailable, SourceFailureGroupType.Network)]
    public async Task GetById_ShouldMapTheOutcome_WhenTheHostRefusesOrFails(FetchOutcomeType outcome, AppErrorType type, SourceFailureGroupType group)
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

    [GeneratedRegex(PostSourceSpecConstants.KeyPattern, RegexOptions.CultureInvariant)]
    private static partial Regex PostSourceKey();
}
