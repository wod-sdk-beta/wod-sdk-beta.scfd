using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace Scfd.Tests.Unit.Posts;

/// <summary>Specifies the text a post is matched by.</summary>
public sealed class PostTextNormalizationTests
{
    [Theory]
    [InlineData("  Flat \t for\u00A0Rent ", "Two\r\n\r\nrooms\u2028near\u3000the\u202Fpark \v\f\u0085", "flat for rent two rooms near the park")]
    [InlineData("", "", "")]
    [InlineData(null, null, "")]
    [InlineData(" \u00A0\r\n", "\t\u2029", "")]
    [InlineData("A\u200BB", null, "a\u200Bb")] // A zero width space is no whitespace.
    [InlineData("Cafe\u0301", "open", "caf\u00E9 open")]
    public void NormalizeText_ShouldLeaveOneSpaceBetweenWords(
        string? title,
        string? text,
        string expected)
    {
        PostDuplicateRules.NormalizeText(Envelope(title, text)).Should().Be(expected);
    }

    [Fact]
    public void NormalizeText_ShouldFinish_WhenTheTextHasMillionsOfGaps()
    {
        const int words = 4_000_000;

        var normalized = PostDuplicateRules.NormalizeText(Envelope(null, string.Concat(Enumerable.Repeat("a\n", words))));

        normalized.Should().HaveLength(words * 2 - 1, "no wall-clock limit cuts a long text");
    }

    private static PostEnvelope Envelope(string? title, string? text)
    {
        return new()
        {
            Type = PostType.Event, Title = title, Text = text, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
    }
}
