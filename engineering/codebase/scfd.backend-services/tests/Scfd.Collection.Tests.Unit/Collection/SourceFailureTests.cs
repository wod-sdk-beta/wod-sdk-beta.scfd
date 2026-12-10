using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Collection.Tests.Unit.Collection;

public sealed class SourceFailureTests
{
    private static readonly Dictionary<FetchOutcomeType, SourceFailureGroupType> Expected = new()
    {
        { FetchOutcomeType.Challenge, SourceFailureGroupType.Blocker },
        { FetchOutcomeType.WaitingRoom, SourceFailureGroupType.Blocker },
        { FetchOutcomeType.Blocked, SourceFailureGroupType.Blocker },
        { FetchOutcomeType.RateLimited, SourceFailureGroupType.Blocker },
        { FetchOutcomeType.LoginRequired, SourceFailureGroupType.Blocker },
        { FetchOutcomeType.RobotsDisallowed, SourceFailureGroupType.Blocker },
        { FetchOutcomeType.Restricted, SourceFailureGroupType.Blocker },
        { FetchOutcomeType.NotApproved, SourceFailureGroupType.Blocker },
        { FetchOutcomeType.NetworkError, SourceFailureGroupType.Network },
        { FetchOutcomeType.FetchTimeout, SourceFailureGroupType.Network },
        { FetchOutcomeType.HttpError, SourceFailureGroupType.Network },
        { FetchOutcomeType.InvalidRedirect, SourceFailureGroupType.Network },
        { FetchOutcomeType.Gone, SourceFailureGroupType.Content },
        { FetchOutcomeType.Unrecognized, SourceFailureGroupType.Content },
        { FetchOutcomeType.UnexpectedContent, SourceFailureGroupType.Content },
        { FetchOutcomeType.DecodeError, SourceFailureGroupType.Content },
        { FetchOutcomeType.ResponseTooLarge, SourceFailureGroupType.Content },
        { FetchOutcomeType.RenderRequired, SourceFailureGroupType.Capability },
        { FetchOutcomeType.CapabilityUnavailable, SourceFailureGroupType.Capability },
        { FetchOutcomeType.ProviderFailed, SourceFailureGroupType.Capability },
        { FetchOutcomeType.QuotaExhausted, SourceFailureGroupType.Capability },
        { FetchOutcomeType.BudgetExceeded, SourceFailureGroupType.Capability },
    };

    public static TheoryData<FetchOutcomeType, SourceFailureGroupType> Rows()
    {
        var rows = new TheoryData<FetchOutcomeType, SourceFailureGroupType>();
        foreach (var (outcome, group) in Expected)
            rows.Add(outcome, group);

        return rows;
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void GroupOf_ShouldPlaceTheOutcomeInItsGroup(FetchOutcomeType outcome, SourceFailureGroupType group)
    {
        SourceFailure.GroupOf(outcome).Should().Be(group);
        new SourceFailure { OutcomeType = outcome }.GroupType.Should().Be(group);
    }

    [Fact]
    public void GroupTable_ShouldHoldARowForEveryOutcomeButOk()
    {
        Expected.Keys.Should().BeEquivalentTo(Enum.GetValues<FetchOutcomeType>().Where(outcome => outcome != FetchOutcomeType.Ok));
    }

    [Theory]
    [InlineData(FetchOutcomeType.Ok)]
    [InlineData((FetchOutcomeType)999)]
    public void GroupOf_ShouldThrow_WhenTheOutcomeIsNoFailure(FetchOutcomeType outcome)
    {
        FluentActions.Invoking(() => SourceFailure.GroupOf(outcome)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new SourceFailure { OutcomeType = outcome }).Should().Throw<ArgumentOutOfRangeException>();
    }
}
