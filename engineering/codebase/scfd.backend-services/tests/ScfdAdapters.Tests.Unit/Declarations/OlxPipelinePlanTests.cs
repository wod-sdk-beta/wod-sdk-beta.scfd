using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Unit.Declarations;

public sealed class OlxPipelinePlanTests
{
    /// <summary>Pins the stored identity of each target; a key is never renamed or reused.</summary>
    [Fact]
    public void Declaration_ShouldKeepEachTargetsKeyAndCategory()
    {
        OlxPipelinePlan.Declaration.ContentSourceKey.Value.Should().Be("olx_uz_website");
        OlxPipelinePlan.Declaration.Targets.Select(target => (target.Key, target.Selection.ExternalCategoryKey)).Should().Equal(
            ("apartments_rent", "real_estate_apartments_long_term_rent"),
            ("houses_rent", "real_estate_houses_long_term_rent"),
            ("daily_rent", "real_estate_daily_rent"),
            ("apartments_sale", "real_estate_apartments_sale"),
            ("houses_sale", "real_estate_houses_sale"),
            ("commercial_rent", "real_estate_commercial_premises_rent"),
            ("commercial_sale", "real_estate_commercial_premises_sale"));
    }

    [Fact]
    public void Declaration_ShouldStartEachTargetAtItsCategoryInTheRegionNewestFirst()
    {
        foreach (var target in OlxPipelinePlan.Declaration.Targets)
        {
            var route = EnumRoutes<OlxExternalCategoryType>.RouteOf(EnumSnakeCaseNames<OlxExternalCategoryType>.Members[target.Selection.ExternalCategoryKey!]);

            target.Selection.Should().Be(new PipelineTargetSelection { ExternalCategoryKey = target.Selection.ExternalCategoryKey, Region = "tashkent" });
            target.Url.Should().Be("https://www.olx.uz" + route + "tashkent/?search%5Border%5D=created_at%3Adesc", target.Key);
        }
    }

    [Fact]
    public void Declaration_ShouldGiveEveryTargetTheSameLimitsAndCadence()
    {
        foreach (var target in OlxPipelinePlan.Declaration.Targets)
        {
            target.Limits.Should().Be(new PipelineLimits
            {
                MaxPages = 50, MaxItems = 60, MaxRequests = 70, MaxBytes = 160_000_000, MaxDuration = TimeSpan.FromMinutes(20), MaxProbes = 100,
            });
            target.Operations.Should().Equal(
                new PipelineOperationSpec { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2), TimeZone = "Asia/Tashkent" },
                new PipelineOperationSpec { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24), TimeZone = "Asia/Tashkent" });
        }
    }
}
