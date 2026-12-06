using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;

namespace Scfd.Collection.Tests.Unit.Collection;

public sealed class SourceFailureTests
{
    private static readonly Dictionary<FetchOutcome, SourceFailureGroup> Expected = new()
    {
        { FetchOutcome.Challenge, SourceFailureGroup.Blocker },
        { FetchOutcome.WaitingRoom, SourceFailureGroup.Blocker },
        { FetchOutcome.Blocked, SourceFailureGroup.Blocker },
        { FetchOutcome.RateLimited, SourceFailureGroup.Blocker },
        { FetchOutcome.LoginRequired, SourceFailureGroup.Blocker },
        { FetchOutcome.RobotsDisallowed, SourceFailureGroup.Blocker },
        { FetchOutcome.Restricted, SourceFailureGroup.Blocker },
        { FetchOutcome.NotApproved, SourceFailureGroup.Blocker },
        { FetchOutcome.NetworkError, SourceFailureGroup.Network },
        { FetchOutcome.FetchTimeout, SourceFailureGroup.Network },
        { FetchOutcome.HttpError, SourceFailureGroup.Network },
        { FetchOutcome.InvalidRedirect, SourceFailureGroup.Network },
        { FetchOutcome.Gone, SourceFailureGroup.Content },
        { FetchOutcome.Unrecognized, SourceFailureGroup.Content },
        { FetchOutcome.UnexpectedContent, SourceFailureGroup.Content },
        { FetchOutcome.DecodeError, SourceFailureGroup.Content },
        { FetchOutcome.ResponseTooLarge, SourceFailureGroup.Content },
        { FetchOutcome.RenderRequired, SourceFailureGroup.Capability },
        { FetchOutcome.CapabilityUnavailable, SourceFailureGroup.Capability },
        { FetchOutcome.ProviderFailed, SourceFailureGroup.Capability },
        { FetchOutcome.QuotaExhausted, SourceFailureGroup.Capability },
        { FetchOutcome.BudgetExceeded, SourceFailureGroup.Capability },
    };

    public static TheoryData<FetchOutcome, SourceFailureGroup> Rows()
    {
        var rows = new TheoryData<FetchOutcome, SourceFailureGroup>();
        foreach (var (outcome, group) in Expected)
            rows.Add(outcome, group);

        return rows;
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void GroupOf_ShouldPlaceTheOutcomeInItsGroup(FetchOutcome outcome, SourceFailureGroup group)
    {
        SourceFailure.GroupOf(outcome).Should().Be(group);
        new SourceFailure { Outcome = outcome }.Group.Should().Be(group);
    }

    [Fact]
    public void GroupTable_ShouldHoldARowForEveryOutcomeButOk()
    {
        Expected.Keys.Should().BeEquivalentTo(Enum.GetValues<FetchOutcome>().Where(outcome => outcome != FetchOutcome.Ok));
    }

    [Theory]
    [InlineData(FetchOutcome.Ok)]
    [InlineData((FetchOutcome)999)]
    public void GroupOf_ShouldThrow_WhenTheOutcomeIsNoFailure(FetchOutcome outcome)
    {
        FluentActions.Invoking(() => SourceFailure.GroupOf(outcome)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new SourceFailure { Outcome = outcome }).Should().Throw<ArgumentOutOfRangeException>();
    }
}
