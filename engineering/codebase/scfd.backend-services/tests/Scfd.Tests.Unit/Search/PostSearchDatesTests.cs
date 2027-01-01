using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace Scfd.Tests.Unit.Search;

/// <summary>Pins the sort a date filter picks and the order that sort gives.</summary>
public sealed class PostSearchDatesTests
{
    private static readonly DateOnly Day = new(2026, 10, 17);
    private static readonly SearchMatch Early = Match(day: 1);
    private static readonly SearchMatch LateFirst = Match(day: 3);
    private static readonly SearchMatch Middle = Match(day: 2);
    private static readonly SearchMatch LateSecond = Match(day: 3);
    private static readonly SearchMatch[] Ranked = [Early, LateFirst, Middle, LateSecond];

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
    public void Order_ShouldPutTheNewestFirstAndKeepTheRankingWithinADay(PostSearchSortType sort)
    {
        PostSearchDates.Order(Ranked, sort).Should().Equal(LateFirst, LateSecond, Middle, Early);
    }

    [Fact]
    public void Order_ShouldPutTheSoonestEventFirstAndKeepTheRankingWithinADay()
    {
        PostSearchDates.Order(Ranked, PostSearchSortType.EventDate).Should().Equal(Early, Middle, LateFirst, LateSecond);
    }

    [Fact]
    public void Order_ShouldLeaveTheRankingAsItIs_WhenSortedByRelevance()
    {
        PostSearchDates.Order(Ranked, PostSearchSortType.Relevance).Should().Equal(Ranked);
    }

    private static SearchMatch Match(int day)
    {
        return new(Guid.NewGuid(), Guid.NewGuid(), 1, Guid.NewGuid(), 0.5, new DateTimeOffset(2026, 10, day, 0, 0, 0, TimeSpan.Zero));
    }
}
