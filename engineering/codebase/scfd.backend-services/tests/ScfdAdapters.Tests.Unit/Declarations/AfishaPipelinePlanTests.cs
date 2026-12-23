using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdAdapters.Tests.Unit.Declarations;

public sealed class AfishaPipelinePlanTests
{
    /// <summary>Pins the stored identity of each target; a key is never renamed or reused.</summary>
    [Fact]
    public void Declaration_ShouldKeepEachTargetsKeySelectionAndUrl()
    {
        AfishaPipelinePlan.Declaration.ContentSourceKey.Value.Should().Be("afisha_website");
        AfishaPipelinePlan.Declaration.Targets.Select(target => (target.Key, target.Selection, target.Url)).Should().Equal(
            ("fashion", new PipelineTargetSelection { Section = "fashion", Locale = "ru" }, "https://www.afisha.uz/ru/fashion"),
            ("exhibitions", new PipelineTargetSelection { Section = "exhibitions", Locale = "ru" }, "https://www.afisha.uz/ru/exhibitions"));
    }

    [Fact]
    public void Declaration_ShouldGiveEveryTargetTheSameLimitsAndCadence()
    {
        foreach (var target in AfishaPipelinePlan.Declaration.Targets)
        {
            target.Limits.Should().Be(new PipelineLimits
            {
                MaxPages = 5, MaxItems = 150, MaxRequests = 180, MaxBytes = 30_000_000, MaxDuration = TimeSpan.FromMinutes(10), MaxProbes = 100,
            });
            target.Operations.Should().Equal(
                new PipelineOperationSpec { Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "0 1,7,13,19 * * *", TimeZone = "Asia/Tashkent" },
                new PipelineOperationSpec { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24), TimeZone = "Asia/Tashkent" });
        }
    }

    [Fact]
    public void Declaration_ShouldHoldEveryTargetTheOcharoRegistryNames_AtTheChannelsUrl()
    {
        var routes = OcharoContentSourceRegistry.Current.Routes(includeInstagram: false, new HashSet<string> { "afisha" });

        AfishaPipelinePlan.Declaration.Targets.Select(target => (target.Key, target.Url)).Should()
            .BeEquivalentTo(routes.Select(route => (route.Channel.TargetKey, route.Channel.Url)));
    }
}
