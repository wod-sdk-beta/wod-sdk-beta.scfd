using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace Scfd.Tests.Unit.Store;

/// <summary>The stage kinds' stored forms: snake_case text in the kind columns, camelCase tokens in a frozen run, which
/// <c>035-stage-names</c> writes the same way.</summary>
public sealed class StageKindStorageTests
{
    [Theory]
    [InlineData(WorkType.PostPreviewCapture, "post_preview_capture")]
    [InlineData(WorkType.PostFollowUpCapture, "post_follow_up_capture")]
    [InlineData(WorkType.PostContentProcessing, "post_content_processing")]
    public void ToText_ShouldNameEachStageInSnakeCase_AndParseItBack(WorkType kind, string text)
    {
        SnakeCaseEnum<WorkType>.ToText(kind).Should().Be(text);
        SnakeCaseEnum<WorkType>.Parse(text).Should().Be(kind);
        SnakeCaseEnum<WorkType>.TryParse(text.ToUpperInvariant(), out var parsed).Should().BeTrue();
        parsed.Should().Be(kind);
    }

    [Theory]
    [InlineData("discover")]
    [InlineData("harvest")]
    [InlineData("process")]
    public void TryParse_ShouldRefuseTheOldStageNames(string old) =>
        SnakeCaseEnum<WorkType>.TryParse(old, out _).Should().BeFalse();

    [Fact]
    public void Write_ShouldKeyAStageKindAndPlanInTheCamelCaseTokens035Writes()
    {
        var plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.PostPreviewCapture] = ["list"], [WorkType.PostFollowUpCapture] = ["detail"], [WorkType.PostContentProcessing] = ["process"],
        };

        var json = StoreJson.Write(new { kind = WorkType.PostFollowUpCapture, plans });

        json.Should().Contain("\"kind\":\"postFollowUpCapture\"").And.Contain("\"postPreviewCapture\":[").And.Contain("\"postFollowUpCapture\":[")
            .And.Contain("\"postContentProcessing\":[");
    }
}
