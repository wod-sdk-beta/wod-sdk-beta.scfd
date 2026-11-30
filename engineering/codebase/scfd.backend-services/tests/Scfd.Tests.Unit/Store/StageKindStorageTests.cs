using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace Scfd.Tests.Unit.Store;

/// <summary>The stage kinds' stored forms: snake_case text in the kind columns, camelCase tokens in a frozen run, which
/// <c>035-stage-names</c> writes the same way.</summary>
public sealed class StageKindStorageTests
{
    [Theory]
    [InlineData(WorkKind.PostPreviewCapture, "post_preview_capture")]
    [InlineData(WorkKind.PostFollowUpCapture, "post_follow_up_capture")]
    [InlineData(WorkKind.PostContentProcessing, "post_content_processing")]
    public void ToText_ShouldNameEachStageInSnakeCase_AndParseItBack(WorkKind kind, string text)
    {
        SnakeCaseEnum<WorkKind>.ToText(kind).Should().Be(text);
        SnakeCaseEnum<WorkKind>.Parse(text).Should().Be(kind);
        SnakeCaseEnum<WorkKind>.TryParse(text.ToUpperInvariant(), out var parsed).Should().BeTrue();
        parsed.Should().Be(kind);
    }

    [Theory]
    [InlineData("discover")]
    [InlineData("harvest")]
    [InlineData("process")]
    public void TryParse_ShouldRefuseTheOldStageNames(string old) =>
        SnakeCaseEnum<WorkKind>.TryParse(old, out _).Should().BeFalse();

    [Fact]
    public void Write_ShouldKeyAStageKindAndPlanInTheCamelCaseTokens035Writes()
    {
        var plans = new Dictionary<WorkKind, IReadOnlyList<string>>
        {
            [WorkKind.PostPreviewCapture] = ["list"], [WorkKind.PostFollowUpCapture] = ["detail"], [WorkKind.PostContentProcessing] = ["process"],
        };

        var json = StoreJson.Write(new { kind = WorkKind.PostFollowUpCapture, plans });

        json.Should().Contain("\"kind\":\"postFollowUpCapture\"").And.Contain("\"postPreviewCapture\":[").And.Contain("\"postFollowUpCapture\":[")
            .And.Contain("\"postContentProcessing\":[");
    }
}
