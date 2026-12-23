using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Subjects;

namespace Scfd.Tests.Unit.Subjects;

/// <summary>The request rules every form of the subject reads applies.</summary>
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
    public void AtOrUnder_ShouldKeepTheNodeAndItsChildren(string? node, string? key, bool expected) =>
        SubjectQueryRules.IsAtOrUnder(node, key).Should().Be(expected);

    [Fact]
    public void Rules_ShouldPassAWellFormedRequest()
    {
        SubjectQueryRules.Search("Visa", 2024, SubjectType.Event, "style-fashion", 20).Should().BeNull();
        SubjectQueryRules.Search(null, null, null, null, 1).Should().BeNull();
        SubjectQueryRules.Posts(2024, SubjectRoleType.Report, 200).Should().BeNull();
        SubjectQueryRules.Calendar(new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 2), SubjectType.Event, null).Should().BeNull("366 days after the first day");
        SubjectQueryRules.Events(500, SubjectType.Listing, "real-estate").Should().BeNull();
    }

    [Fact]
    public void Rules_ShouldRefuseEachMalformedValue_AsValidation()
    {
        AppError?[] refused =
        [
            SubjectQueryRules.Search(new string('q', 301), null, null, null, 20), SubjectQueryRules.Search("q", null, (SubjectType)99, null, 20),
            SubjectQueryRules.Search("q", null, null, "style fashion", 20), SubjectQueryRules.Search("q", null, null, null, 101),
            SubjectQueryRules.Search("q", 1899, null, null, 20),
            SubjectQueryRules.Posts(1899, null, 50), SubjectQueryRules.Posts(null, (SubjectRoleType)99, 50), SubjectQueryRules.Posts(null, null, 201),
            SubjectQueryRules.Calendar(new DateOnly(2026, 2, 1), new DateOnly(2026, 1, 31), null, null),
            SubjectQueryRules.Calendar(new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 3), null, null),
            SubjectQueryRules.Events(0, null, null), SubjectQueryRules.Events(501, null, null), SubjectQueryRules.Events(10, null, "Style/"),
        ];

        refused.Should().OnlyContain(error => error != null && error.Type == AppErrorType.Validation);
    }
}
