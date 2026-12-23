using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module;

internal static class ScheduleProvisioning
{
    /// <summary>Lists the capture and check rows the startup sync gave a planned pipeline, as if turned on.</summary>
    /// <param name="pipeline">The planned pipeline.</param>
    internal static List<ScheduleDeclaration> Planned(PipelineModel pipeline) =>
    [
        .. pipeline.Schedules.Where(row => row.Type is WorkType.Capture or WorkType.Check && row.ModeType != ScheduleModeType.Manual)
            .Select(row => new ScheduleDeclaration
            {
                Type = row.Type, ModeType = row.ModeType, Every = row.Every, MaxEvery = row.MaxEvery, Cron = row.Cron,
                TimeZone = row.TimeZone, Window = row.Window, IsEnabled = true, Stage = row.Stage,
            }),
    ];

    /// <summary>Lists the requested schedules an operator turned off, which setup leaves off.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="requested">The schedules setup was asked to turn on.</param>
    internal static IReadOnlyList<WorkType> LeftOff(PipelineModel pipeline, IReadOnlyList<ScheduleDeclaration> requested) =>
    [
        .. pipeline.Schedules.Where(row => row.TurnedOffAtUtc is not null && requested.Any(item => item.IsEnabled && item.Type == row.Type))
            .Select(row => row.Type),
    ];
}
