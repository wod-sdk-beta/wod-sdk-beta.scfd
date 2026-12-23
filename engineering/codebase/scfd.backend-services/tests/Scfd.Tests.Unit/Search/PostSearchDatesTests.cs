using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace Scfd.Tests.Unit.Search;

/// <summary>Pins the date range a search accepts, the sort it picks and the order that sort gives.</summary>
public sealed class PostSearchDatesTests
{
    private static readonly DateOnly Day = new(2026, 10, 17);
    private static readonly SearchMatch Early = Match(day: 1);
    private static readonly SearchMatch LateFirst = Match(day: 3);
    private static readonly SearchMatch Middle = Match(day: 2);
    private static readonly SearchMatch LateSecond = Match(day: 3);
    private static readonly SearchMatch[] Ranked = [Early, LateFirst, Middle, LateSecond];

    [Fact]
    public void Validate_ShouldAcceptNoFilterAndARangeWithEitherBound()
    {
        PostSearchDates.Validate(null).Should().BeNull();
        PostSearchDates.Validate(new(PostSearchDateType.PostDate, Start: Day)).Should().BeNull();
        PostSearchDates.Validate(new(PostSearchDateType.CollectedDate, End: Day)).Should().BeNull();
        PostSearchDates.Validate(new(PostSearchDateType.EventDate, Day, Day)).Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData((PostSearchDateType)99)]
    public void Validate_ShouldRefuseAMissingOrUnknownDateType(PostSearchDateType? type) =>
        PostSearchDates.Validate(new(type, Day))!.Type.Should().Be(AppErrorType.Validation);

    [Fact]
    public void Validate_ShouldRefuseARangeWithoutBoundsOrBackwards()
    {
        PostSearchDates.Validate(new(PostSearchDateType.PostDate))!.Type.Should().Be(AppErrorType.Validation);
        PostSearchDates.Validate(new(PostSearchDateType.PostDate, Day, Day.AddDays(-1)))!.Type.Should().Be(AppErrorType.Validation);
    }

    [Theory]
    [InlineData(null, PostSearchSortType.Relevance)]
    [InlineData(PostSearchDateType.PostDate, PostSearchSortType.PostDate)]
    [InlineData(PostSearchDateType.CollectedDate, PostSearchSortType.CollectedDate)]
    [InlineData(PostSearchDateType.EventDate, PostSearchSortType.EventDate)]
    public void SortBy_ShouldFollowTheDateTypeAndFallBackToRelevance(PostSearchDateType? type, PostSearchSortType expected)
    {
        var criteria = new PostSearchCriteria { DateFilter = type is null ? null : new(type, Day) };

        PostSearchDates.SortBy(criteria).Should().Be(expected);
    }

    [Theory]
    [InlineData(PostSearchSortType.PostDate)]
    [InlineData(PostSearchSortType.CollectedDate)]
    public void Order_ShouldPutTheNewestFirstAndKeepTheRankingWithinADay(PostSearchSortType sort) =>
        PostSearchDates.Order(Ranked, sort).Should().Equal(LateFirst, LateSecond, Middle, Early);

    [Fact]
    public void Order_ShouldPutTheSoonestEventFirstAndKeepTheRankingWithinADay() =>
        PostSearchDates.Order(Ranked, PostSearchSortType.EventDate).Should().Equal(Early, Middle, LateFirst, LateSecond);

    [Fact]
    public void Order_ShouldLeaveTheRankingAsItIs_WhenSortedByRelevance() =>
        PostSearchDates.Order(Ranked, PostSearchSortType.Relevance).Should().Equal(Ranked);

    private static SearchMatch Match(int day) =>
        new(Guid.NewGuid(), Guid.NewGuid(), 1, Guid.NewGuid(), 0.5, new DateTimeOffset(2026, 10, day, 0, 0, 0, TimeSpan.Zero));
}
