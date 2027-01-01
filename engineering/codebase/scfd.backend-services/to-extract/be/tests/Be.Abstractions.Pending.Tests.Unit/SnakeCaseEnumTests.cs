using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Tests the mapping of an enum to the snake_case text a store keeps.</summary>
public sealed class SnakeCaseEnumTests
{
    private enum SampleOutcomeType { PostFollowUpCapture, RateLimited, Challenge }

    private enum ClashingType { V2, V_2 }

    private enum WideType : long { Wide = 5_000_000_000 }

    [Fact]
    public void Parse_ShouldRoundTripEveryValue_WhenTheTextCameFromToText()
    {
        foreach (var value in Enum.GetValues<SampleOutcomeType>())
            SnakeCaseEnum<SampleOutcomeType>.Parse(SnakeCaseEnum<SampleOutcomeType>.ToText(value)).Should().Be(value);

        SnakeCaseEnum<SampleOutcomeType>.ToText(SampleOutcomeType.PostFollowUpCapture).Should().Be("post_follow_up_capture");
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("RateLimited")]
    public void Parse_ShouldThrow_WhenTheTextIsNotAStoredOne(string text)
    {
        FluentActions.Invoking(() => SnakeCaseEnum<SampleOutcomeType>.Parse(text)).Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("rate_limited", true)]
    [InlineData("RATE_LIMITED", true)]
    [InlineData("RateLimited", false)]
    public void TryParse_ShouldReadTheStoredText_InAnyCase(string text, bool isRead)
    {
        SnakeCaseEnum<SampleOutcomeType>.TryParse(text, out _).Should().Be(isRead);
    }

    [Theory]
    [InlineData("rate_limited")]
    [InlineData("RateLimited")]
    [InlineData("ratelimited")]
    public void ReadStored_ShouldReadTheSnakeCaseText_AndTheMemberNameAnOlderWriterLeft(string stored)
    {
        SnakeCaseEnum<SampleOutcomeType>.ReadStored(stored).Should().Be(SampleOutcomeType.RateLimited);
    }

    [Fact]
    public void TryParse_ShouldReadNothing_WhenThereIsNoText()
    {
        SnakeCaseEnum<SampleOutcomeType>.TryParse(null, out _).Should().BeFalse();
    }

    [Fact]
    public void ToText_ShouldNameTheMembers_WhenTwoShareAStoredText()
    {
        FluentActions.Invoking(() => SnakeCaseEnum<ClashingType>.Parse("v_2")).Should().Throw<InvalidOperationException>().WithMessage("*V2, V_2*rename one*");
    }

    [Fact]
    public void ReadStored_ShouldReadNoNumber_OfAnyLength()
    {
        SnakeCaseEnum<WideType>.ReadStored("5000000000").Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("failed")]
    [InlineData("2")]
    [InlineData("Challenge,RateLimited")]
    public void ReadStored_ShouldReadNoValue_WhenTheTextNamesNone(string? stored)
    {
        SnakeCaseEnum<SampleOutcomeType>.ReadStored(stored).Should().BeNull();
    }
}
