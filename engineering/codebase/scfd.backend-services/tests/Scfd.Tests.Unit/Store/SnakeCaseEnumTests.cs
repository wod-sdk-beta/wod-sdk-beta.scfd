using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Postgres;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Unit.Store;

/// <summary>Enums travel to the store as the snake_case text the schema's CHECK constraints name.</summary>
public sealed class SnakeCaseEnumTests
{
    // A native column's labels come from core's translator, so a digit splits there as in a text column.
    [Fact]
    public void NativeColumnLabel_ShouldSplitADigit_AsTheStoredTextDoes()
    {
        new CaseStyleNameTranslator(CaseStyle.Snake).TranslateMemberName("Utf8Text").Should().Be(SnakeCaseNames.Of("Utf8Text")).And.Be("utf_8_text");
    }

    [Theory]
    [InlineData(typeof(PlatformInstanceType))]
    [InlineData(typeof(ContentSourceReadMethod))]
    [InlineData(typeof(RobotsPolicyType))]
    [InlineData(typeof(ContentSourceStatus))]
    public void NativeColumnLabel_ShouldBeTheStoredText_ForEveryMember(Type type)
    {
        var labels = new CaseStyleNameTranslator(CaseStyle.Snake);

        Enum.GetNames(type).Should().AllSatisfy(name => labels.TranslateMemberName(name).Should().Be(SnakeCaseNames.Of(name)));
    }

    [Theory]
    [InlineData(PlatformInstanceType.YouTube, "you_tube")]
    [InlineData(ContentSourceStatus.PreviewUnavailable, "preview_unavailable")]
    [InlineData(PlatformInstanceType.WhatsApp, "whats_app")]
    [InlineData(PlatformInstanceType.TikTok, "tik_tok")]
    public void ToText_ShouldWriteSnakeCase_WhenTheNameHasSeveralWords(Enum value, string expected)
    {
        var text = value switch
        {
            PlatformInstanceType type => SnakeCaseEnum<PlatformInstanceType>.ToText(type),
            ContentSourceStatus state => SnakeCaseEnum<ContentSourceStatus>.ToText(state),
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
        var parse = () => SnakeCaseEnum<PipelineStatus>.Parse("Unknown");

        parse.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData("rate_limited", FetchOutcomeType.RateLimited)]
    [InlineData("RateLimited", FetchOutcomeType.RateLimited)]
    [InlineData("response_too_large", FetchOutcomeType.ResponseTooLarge)]
    [InlineData("Challenge", FetchOutcomeType.Challenge)]
    public void ReadStored_ShouldReadTheSnakeCaseText_AndTheMemberNameAnOlderWriterLeft(string stored, FetchOutcomeType expected)
    {
        SnakeCaseEnum<FetchOutcomeType>.ReadStored(stored).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("failed")]
    [InlineData("captcha")]
    [InlineData("3")]
    [InlineData("Challenge,RateLimited")]
    public void ReadStored_ShouldReadNoValue_WhenTheTextNamesNone(string? stored)
    {
        SnakeCaseEnum<FetchOutcomeType>.ReadStored(stored).Should().BeNull();
    }
}
