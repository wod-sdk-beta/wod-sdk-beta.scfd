using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.ScfdAdapters;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module;

namespace ScfdAdapters.Tests.Unit;

/// <summary>The cadences a profile turns on for an existing section, none once schedules were turned off.</summary>
public sealed class ScheduleProvisioningTests
{
    private static readonly ScheduleDeclaration[] Defaults =
    [
        new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) },
        new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24) },
    ];

    [Fact]
    public void ToTurnOn_ShouldBeEmpty_WhenThePipelineWasTurnedOffAutomatically()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false), Row(WorkType.Check, isEnabled: false)) with
        {
            AutoOff = new() { AtUtc = DateTimeOffset.UtcNow, RunId = Guid.NewGuid(), Failures = 10, ReasonType = FetchOutcomeType.Blocked },
        };

        ScheduleSwitchRules.ToTurnOn(pipeline, Defaults).Should().BeEmpty("the setup leaves a turned-off pipeline as it is");
        ScheduleSwitchRules.ToTurnOn(pipeline with { Schedules = [] }, Defaults).Should().BeEmpty("a missing row is not added either");
    }

    [Fact]
    public void ToTurnOn_ShouldNameTheDisabledRowsAndTheMissingOnes_WhenThePipelineHasNoAutoOff()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false));

        ScheduleSwitchRules.ToTurnOn(pipeline, Defaults).Should().Equal(Defaults);
        ScheduleSwitchRules.ToTurnOn(pipeline, [.. Defaults.Select(row => row with { IsEnabled = false })]).Should().BeEmpty("nobody asked for schedules");
    }

    [Fact]
    public void ToTurnOn_ShouldLeaveARowOff_WhenAnOperatorTurnedItOff()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false) with { TurnedOffAtUtc = DateTimeOffset.UtcNow }, Row(WorkType.Check, isEnabled: false));

        ScheduleSwitchRules.ToTurnOn(pipeline, Defaults).Should().ContainSingle().Which.Type.Should().Be(WorkType.Check);
        ScheduleProvisioning.LeftOff(pipeline, Defaults).Should().Equal(WorkType.Capture);
        ScheduleProvisioning.LeftOff(pipeline, [.. Defaults.Select(row => row with { IsEnabled = false })]).Should().BeEmpty("nobody asked for schedules");
    }

    [Fact]
    public void ToTurnOn_ShouldLeaveAManualRowOff_AsItHasNoCadence()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false) with { ModeType = ScheduleModeType.Manual }, Row(WorkType.Check, isEnabled: true));

        ScheduleSwitchRules.ToTurnOn(pipeline, Defaults).Should().BeEmpty();
    }

    [Fact]
    public void Planned_ShouldAskForTheCaptureAndCheckRowsOnly_AsTheyAreStored()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false) with { Every = TimeSpan.FromHours(6) }, Row(WorkType.PostPreviewCapture, isEnabled: false),
            Row(WorkType.Check, isEnabled: false) with { ModeType = ScheduleModeType.Manual }) with { TargetKey = "rent" };

        ScheduleProvisioning.Planned(pipeline, "market_site", [Plan(WorkType.Capture, WorkType.Check)]).Should().ContainSingle().Which.Should()
            .BeEquivalentTo(new ScheduleDeclaration
            {
                Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6), IsEnabled = true,
            });
    }

    [Theory]
    [InlineData("market_site", "rent")]
    [InlineData("market_site", "sale")]
    [InlineData("other_site", "rent")]
    public void Planned_ShouldLeaveOutARowThePlanDoesNotDeclareForThePipeline(string source, string target)
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false), Row(WorkType.Check, isEnabled: false)) with { TargetKey = target };

        var asked = ScheduleProvisioning.Planned(pipeline, source, [Plan(WorkType.Capture)]);

        asked.Select(row => row.Type).Should().Equal(source == "market_site" && target == "rent" ? [WorkType.Capture] : []);
    }

    [Fact]
    public void ToTurnOn_ShouldBeEmpty_WhenEveryRowIsAlreadyOn()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: true), Row(WorkType.Check, isEnabled: true));

        ScheduleSwitchRules.ToTurnOn(pipeline, Defaults).Should().BeEmpty();
    }

    [Fact]
    public void ToTurnOn_ShouldKeepCaptureOff_WhenTheSectionRunsTheStagedPath()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false), Row(WorkType.PostPreviewCapture, isEnabled: true));

        ScheduleSwitchRules.ToTurnOn(pipeline, Defaults).Should().ContainSingle().Which.Type.Should().Be(WorkType.Check);
    }

    private static PipelinePlanDeclaration Plan(params WorkType[] operations)
    {
        return new()
        {
            ContentSourceKey = new ContentSourceKey("market_site"),
            Targets =
            [
                new()
                {
                    Key = "rent", Name = "Rent", Selection = new() { ExternalCategoryKey = "rent" }, Url = "https://market.example/rent/", Limits = new(),
                    Operations = [.. operations.Select(type => new PipelineOperationSpec { Type = type, ModeType = ScheduleModeType.Interval })],
                },
            ],
        };
    }

    private static PipelineModel Pipeline(params ScheduleModel[] schedules)
    {
        return new()
        {
            Id = Guid.NewGuid(), ContentSourceId = Guid.NewGuid(), ScopeKey = "*", Scope = new(),
            Status = PipelineStatus.Active, IsPinned = false, Limits = new(),
            Steps = new Dictionary<string, StepOverride>(), Schedules = schedules, CreatedAtUtc = DateTimeOffset.UtcNow,
        };
    }

    private static ScheduleModel Row(WorkType kind, bool isEnabled)
    {
        return new()
        {
            Id = Guid.NewGuid(), Type = kind, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1),
            TimeZone = "Asia/Tashkent", IsEnabled = isEnabled,
        };
    }
}
