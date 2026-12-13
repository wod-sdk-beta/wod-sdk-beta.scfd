using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Tests the snake_case conversion and the enum snake_case names reader.</summary>
public sealed class SnakeCaseNamesTests
{
    /// <summary>An identifier splits at case, acronym and digit boundaries and at separators.</summary>
    [Theory]
    [InlineData("PostFollowUpCapture", "post_follow_up_capture")]
    [InlineData("TVStand", "tv_stand")]
    [InlineData("TvStand", "tv_stand")]
    [InlineData("HTTPServer", "http_server")]
    [InlineData("Version2Beta", "version_2_beta")]
    [InlineData("already_snake", "already_snake")]
    [InlineData("Kebab-Case Words", "kebab_case_words")]
    [InlineData("", "")]
    public void Of_ShouldSplitAnIdentifierIntoLowercaseWords(string value, string expected)
    {
        SnakeCaseNames.Of(value).Should().Be(expected);
    }

    /// <summary>The reader names every member and finds it back by that name.</summary>
    [Fact]
    public void Names_ShouldNameEveryMember_AndMembersShouldFindItBack()
    {
        EnumSnakeCaseNames<StoredType>.Names[StoredType.PostCapture].Should().Be("post_capture");
        EnumSnakeCaseNames<StoredType>.Members["post_capture"].Should().Be(StoredType.PostCapture);
    }

    /// <summary>G4: two members that share a snake_case name make the reverse lookup refuse, naming both.</summary>
    [Fact]
    public void Members_ShouldThrow_WhenTwoMembersShareASnakeCaseName()
    {
        FluentActions.Invoking(() => EnumSnakeCaseNames<CollidingType>.Members)
            .Should().Throw<InvalidOperationException>().WithMessage("*TVStand, TvStand*tv_stand*");
    }

    private enum StoredType
    {
        PostCapture,
        RunStart,
    }

    private enum CollidingType
    {
        TVStand,
        TvStand,
    }
}
