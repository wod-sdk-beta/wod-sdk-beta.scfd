using AwesomeAssertions;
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
    public void EnabledCadence_ShouldReturnNull_WhenThePipelineWasTurnedOffAutomatically()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false), Row(WorkType.Check, isEnabled: false)) with
        {
            AutoOff = new() { AtUtc = DateTimeOffset.UtcNow, RunId = Guid.NewGuid(), Failures = 10, ReasonType = FetchOutcomeType.Blocked },
        };

        ScheduleProvisioning.EnabledCadence(pipeline, Defaults).Should().BeNull("the setup leaves a turned-off pipeline as it is");
        ScheduleProvisioning.EnabledCadence(pipeline with { Schedules = [] }, Defaults).Should().BeNull("a missing row is not added either");
    }

    [Fact]
    public void EnabledCadence_ShouldTurnOnTheDisabledRowsAndAddTheMissingOnes_WhenThePipelineHasNoAutoOff()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false));

        var cadence = ScheduleProvisioning.EnabledCadence(pipeline, Defaults);

        cadence.Should().NotBeNull();
        cadence!.Select(row => (row.Type, row.IsEnabled)).Should().BeEquivalentTo([(WorkType.Capture, true), (WorkType.Check, true)]);
    }

    [Fact]
    public void EnabledCadence_ShouldLeaveARowOff_WhenAnOperatorTurnedItOff()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false) with { TurnedOffAtUtc = DateTimeOffset.UtcNow }, Row(WorkType.Check, isEnabled: false));

        var cadence = ScheduleProvisioning.EnabledCadence(pipeline, Defaults);

        cadence!.Select(row => (row.Type, row.IsEnabled)).Should().BeEquivalentTo([(WorkType.Capture, false), (WorkType.Check, true)]);
        ScheduleProvisioning.LeftOff(pipeline, Defaults).Should().Equal(WorkType.Capture);
        ScheduleProvisioning.LeftOff(pipeline, [.. Defaults.Select(row => row with { IsEnabled = false })]).Should().BeEmpty("nobody asked for schedules");
    }

    [Fact]
    public void Planned_ShouldAskForTheCaptureAndCheckRowsOnly_AsTheyAreStored()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false) with { Every = TimeSpan.FromHours(6) }, Row(WorkType.PostPreviewCapture, isEnabled: false),
            Row(WorkType.Check, isEnabled: false) with { ModeType = ScheduleModeType.Manual });

        ScheduleProvisioning.Planned(pipeline).Should().ContainSingle().Which.Should().BeEquivalentTo(
            new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6), IsEnabled = true });
    }

    [Fact]
    public void EnabledCadence_ShouldReturnNull_WhenEveryRowIsAlreadyOn()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: true), Row(WorkType.Check, isEnabled: true));

        ScheduleProvisioning.EnabledCadence(pipeline, Defaults).Should().BeNull();
    }

    [Fact]
    public void EnabledCadence_ShouldKeepCaptureOff_WhenTheSectionRunsTheStagedPath()
    {
        var pipeline = Pipeline(Row(WorkType.Capture, isEnabled: false), Row(WorkType.PostPreviewCapture, isEnabled: true));

        var cadence = ScheduleProvisioning.EnabledCadence(pipeline, Defaults);

        cadence.Should().NotBeNull();
        cadence!.Single(row => row.Type == WorkType.Capture).IsEnabled.Should().BeFalse();
        cadence.Single(row => row.Type == WorkType.Check).IsEnabled.Should().BeTrue();
    }

    private static PipelineModel Pipeline(params ScheduleModel[] schedules) => new()
    {
        Id = Guid.NewGuid(), ContentSourceId = Guid.NewGuid(), ScopeKey = "*", Scope = new(),
        Status = PipelineStatus.Active, IsPinned = false, AiModeType = AiModeType.Off, Limits = new(),
        Steps = new Dictionary<string, StepOverride>(), Schedules = schedules, CreatedAtUtc = DateTimeOffset.UtcNow,
    };

    private static ScheduleModel Row(WorkType kind, bool isEnabled) => new()
    {
        Id = Guid.NewGuid(), Type = kind, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1),
        TimeZone = "Asia/Tashkent", IsEnabled = isEnabled,
    };
}
