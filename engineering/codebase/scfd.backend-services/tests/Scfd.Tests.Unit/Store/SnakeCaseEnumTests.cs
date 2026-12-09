using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace Scfd.Tests.Unit.Store;

/// <summary>Enums travel to the store as the snake_case text the schema's CHECK constraints name.</summary>
public sealed class SnakeCaseEnumTests
{
    [Theory]
    [InlineData(PostSourcePosture.LicensedProvider, "licensed_provider")]
    [InlineData(PostSourceStatus.PreviewUnavailable, "preview_unavailable")]
    [InlineData(PostSourceFamily.Whatsapp, "whatsapp")]
    [InlineData(PostSourceFamily.X, "x")]
    public void ToText_ShouldWriteSnakeCase_WhenTheNameHasSeveralWords(Enum value, string expected)
    {
        var text = value switch
        {
            PostSourcePosture posture => SnakeCaseEnum<PostSourcePosture>.ToText(posture),
            PostSourceStatus state => SnakeCaseEnum<PostSourceStatus>.ToText(state),
            PostSourceFamily family => SnakeCaseEnum<PostSourceFamily>.ToText(family),
            _ => throw new ArgumentOutOfRangeException(nameof(value)),
        };

        text.Should().Be(expected);
    }

    [Fact]
    public void Parse_ShouldRoundTripEveryValue_WhenTheTextCameFromToText()
    {
        foreach (var state in Enum.GetValues<PipelineStatus>())
            SnakeCaseEnum<PipelineStatus>.Parse(SnakeCaseEnum<PipelineStatus>.ToText(state)).Should().Be(state);
    }

    [Fact]
    public void Parse_ShouldThrow_WhenTheTextIsUnknown()
    {
        var parse = () => SnakeCaseEnum<PipelineStatus>.Parse("PendingApproval");

        parse.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("rate_limited", FetchOutcomeType.RateLimited)]
    [InlineData("RateLimited", FetchOutcomeType.RateLimited)]
    [InlineData("response_too_large", FetchOutcomeType.ResponseTooLarge)]
    [InlineData("Challenge", FetchOutcomeType.Challenge)]
    public void ReadStored_ShouldReadTheSnakeCaseText_AndTheMemberNameAnOlderWriterLeft(string stored, FetchOutcomeType expected) =>
        SnakeCaseEnum<FetchOutcomeType>.ReadStored(stored).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("failed")]
    [InlineData("captcha")]
    [InlineData("3")]
    [InlineData("Challenge,RateLimited")]
    public void ReadStored_ShouldReadNoValue_WhenTheTextNamesNone(string? stored) =>
        SnakeCaseEnum<FetchOutcomeType>.ReadStored(stored).Should().BeNull();
}
