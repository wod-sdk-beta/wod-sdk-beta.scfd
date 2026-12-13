using AwesomeAssertions;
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
}
