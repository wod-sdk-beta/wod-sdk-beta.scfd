using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Subjects;

namespace Scfd.Tests.Unit.Subjects;

/// <summary>Checks how the subject reads take a filter value.</summary>
public sealed class SubjectQueryRulesTests
{
    [Fact]
    public void Normalize_ShouldTrimAndLowercase_AndDropBlanks()
    {
        SubjectQueryRules.Normalize("  Style-Fashion ").Should().Be("style-fashion");
        SubjectQueryRules.Normalize("   ").Should().BeNull();
        SubjectQueryRules.Text("  Visa Fashion Week ").Should().Be("Visa Fashion Week");
        SubjectQueryRules.Text(null).Should().BeNull();
    }

    [Theory]
    [InlineData("style-fashion/womens-fashion", "style-fashion", true)]
    [InlineData("style-fashion", "style-fashion", true)]
    [InlineData("style-fashion-x", "style-fashion", false)]
    [InlineData(null, "style-fashion", false)]
    [InlineData(null, null, true)]
    public void AtOrUnder_ShouldKeepTheNodeAndItsChildren(
        string? node,
        string? key,
        bool expected)
    {
        SubjectQueryRules.IsAtOrUnder(node, key).Should().Be(expected);
    }
}
