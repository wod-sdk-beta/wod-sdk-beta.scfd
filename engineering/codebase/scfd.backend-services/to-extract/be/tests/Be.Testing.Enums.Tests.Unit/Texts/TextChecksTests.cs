using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Testing.Texts;

namespace Be.Testing.Enums.Tests.Unit.Texts;

/// <summary>Tests the text check on sample texts.</summary>
public sealed class TextChecksTests
{
    /// <summary>A trimmed text within the limit passes.</summary>
    [Theory]
    [InlineData("OLX")]
    [InlineData("Sample market")]
    [InlineData("abcde")]
    public void FailureOf_ShouldPass_ATrimmedTextWithinTheLimit(string value)
    {
        TextChecks.FailureOf(value, "sample name", 5 + 8).Should().BeNull();
    }

    /// <summary>A missing, empty or blank text fails, naming the subject.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FailureOf_ShouldFail_AMissingText(string? value)
    {
        TextChecks.FailureOf(value, "sample name", 10).Should().Be("Supply the sample name.");
    }

    /// <summary>A text at the limit passes; one over it fails.</summary>
    [Fact]
    public void FailureOf_ShouldPass_ATextAtTheLimit_AndFailOneOverIt()
    {
        TextChecks.FailureOf(new string('n', 10), "sample name", 10).Should().BeNull();
        TextChecks.FailureOf(new string('n', 11), "sample name", 10).Should().Be("Supply the sample name within 10 characters.");
    }

    /// <summary>Outer whitespace fails.</summary>
    [Theory]
    [InlineData("OLX ")]
    [InlineData(" OLX")]
    [InlineData("OLX\n")]
    public void FailureOf_ShouldFail_OuterWhitespace(string value)
    {
        TextChecks.FailureOf(value, "sample name", 10).Should().Be("Supply the sample name without leading or trailing whitespace.");
    }

    /// <summary>A localized text is checked in each language, and the failure names the language.</summary>
    [Theory]
    [InlineData("Tea", "Чай", null)]
    [InlineData("Tea ", "Чай", "Supply the sample name without leading or trailing whitespace.")]
    [InlineData("Tea", "Чёрный чай", "Supply the sample name (ru) within 5 characters.")]
    [InlineData("Tea", " Чай", "Supply the sample name (ru) without leading or trailing whitespace.")]
    public void FailureOf_ShouldCheckEveryLanguage_WhenTheTextHasTranslations(
        string text,
        string russian,
        string? expected)
    {
        TextChecks.FailureOf(new LocalizedText(text, new Dictionary<string, string> { ["ru"] = russian }), "sample name", 5).Should().Be(expected);
        TextChecks.FailureOf((LocalizedText?)null, "sample name", 5).Should().Be("Supply the sample name.");
    }

    /// <summary>Each text must have the languages of the service, and no other.</summary>
    [Fact]
    public void Languages_ShouldNameEachMissingAndUnknownLanguage_WhenATextDiffersFromTheSet()
    {
        var tea = new LocalizedText("Tea", new Dictionary<string, string> { ["ru"] = "Чай", ["uz"] = "Choy" });
        var coffee = new LocalizedText("Coffee", new Dictionary<string, string> { ["ru"] = "Кофе", ["kk"] = "Кофе" });

        TextChecks.Languages([tea, tea], ["ru", "uz"]).Should().BeEmpty();
        TextChecks.Languages([tea, coffee, coffee], ["ru", "uz"]).Should().Equal(
            "Write 'Coffee' in 'uz'.", "Remove the language 'kk' from 'Coffee'.");
    }
}
