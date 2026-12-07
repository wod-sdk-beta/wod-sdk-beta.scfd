using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module;

namespace ScfdAdapters.Tests.Unit;

/// <summary>Checks which cadences a profile turns on for a section that already exists: none for a pipeline whose schedules
/// were turned off automatically, and today's answer for every other.</summary>
public sealed class ScheduleProvisioningTests
{
    private static readonly ScheduleDeclaration[] Defaults =
    [
        new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) },
        new() { Kind = WorkKind.Check, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(24) },
    ];

    [Fact]
    public void EnabledCadence_ShouldReturnNull_WhenThePipelineWasTurnedOffAutomatically()
    {
        var pipeline = Pipeline(Row(WorkKind.Capture, isEnabled: false), Row(WorkKind.Check, isEnabled: false)) with
        {
            AutoOff = new() { AtUtc = DateTimeOffset.UtcNow, RunId = Guid.NewGuid(), Failures = 10, Reason = FetchOutcome.Blocked },
        };

        ScheduleProvisioning.EnabledCadence(pipeline, Defaults).Should().BeNull("the setup leaves a turned-off pipeline as it is");
        ScheduleProvisioning.EnabledCadence(pipeline with { Schedules = [] }, Defaults).Should().BeNull("a missing row is not added either");
    }

    [Fact]
    public void EnabledCadence_ShouldTurnOnTheDisabledRowsAndAddTheMissingOnes_WhenThePipelineHasNoAutoOff()
    {
        var pipeline = Pipeline(Row(WorkKind.Capture, isEnabled: false));

        var cadence = ScheduleProvisioning.EnabledCadence(pipeline, Defaults);

        cadence.Should().NotBeNull();
        cadence!.Select(row => (row.Kind, row.IsEnabled)).Should().BeEquivalentTo([(WorkKind.Capture, true), (WorkKind.Check, true)]);
    }

    [Fact]
    public void EnabledCadence_ShouldReturnNull_WhenEveryRowIsAlreadyOn()
    {
        var pipeline = Pipeline(Row(WorkKind.Capture, isEnabled: true), Row(WorkKind.Check, isEnabled: true));

        ScheduleProvisioning.EnabledCadence(pipeline, Defaults).Should().BeNull();
    }

    [Fact]
    public void EnabledCadence_ShouldKeepCaptureOff_WhenTheSectionRunsTheStagedPath()
    {
        var pipeline = Pipeline(Row(WorkKind.Capture, isEnabled: false), Row(WorkKind.PostPreviewCapture, isEnabled: true));

        var cadence = ScheduleProvisioning.EnabledCadence(pipeline, Defaults);

        cadence.Should().NotBeNull();
        cadence!.Single(row => row.Kind == WorkKind.Capture).IsEnabled.Should().BeFalse();
        cadence.Single(row => row.Kind == WorkKind.Check).IsEnabled.Should().BeTrue();
    }

    private static PipelineModel Pipeline(params ScheduleModel[] schedules) => new()
    {
        Id = Guid.NewGuid(), PostSourceId = Guid.NewGuid(), ScopeKey = "*", Scope = new(),
        State = PipelineState.Active, IsPinned = false, Ai = AiMode.Off, Limits = new(),
        Steps = new Dictionary<string, StepOverride>(), Schedules = schedules, CreatedAtUtc = DateTimeOffset.UtcNow,
    };

    private static ScheduleModel Row(WorkKind kind, bool isEnabled) => new()
    {
        Id = Guid.NewGuid(), Kind = kind, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1),
        TimeZone = "Asia/Tashkent", IsEnabled = isEnabled,
    };
}
