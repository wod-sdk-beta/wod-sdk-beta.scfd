using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module;

internal static class ScheduleProvisioning
{
    /// <summary>Lists the capture and check rows the startup sync gave a planned pipeline, as if turned on.</summary>
    /// <param name="pipeline">The planned pipeline.</param>
    internal static List<ScheduleDeclaration> Planned(PipelineModel pipeline) =>
    [
        .. pipeline.Schedules.Where(row => row.Type is WorkType.Capture or WorkType.Check && row.ModeType != ScheduleModeType.Manual)
            .Select(row => Declare(row, isEnabled: true)),
    ];

    /// <summary>Lists the requested schedules an operator turned off, which setup leaves off.</summary>
    /// <param name="pipeline">The pipeline.</param>
    /// <param name="requested">The schedules setup was asked to turn on.</param>
    internal static IReadOnlyList<WorkType> LeftOff(PipelineModel pipeline, IReadOnlyList<ScheduleDeclaration> requested) =>
    [
        .. pipeline.Schedules.Where(row => row.TurnedOffAtUtc is not null && requested.Any(item => item.IsEnabled && item.Type == row.Type))
            .Select(row => row.Type),
    ];

    /// <summary>Enables profile cadences, keeping the section's staged path and operator settings.</summary>
    /// <remarks>Returns null for a pipeline whose schedules went off automatically (<c>AutoOff</c>).</remarks>
    internal static List<ScheduleDeclaration>? EnabledCadence(PipelineModel pipeline, IReadOnlyList<ScheduleDeclaration> defaults)
    {
        if (pipeline.AutoOff is not null)
            return null;

        bool staged = pipeline.Schedules.Any(row => row.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
            && row.IsEnabled && row.ModeType != ScheduleModeType.Manual && row.Stage?.IsDisabled is not true);
        var missing = defaults.Where(row => row.IsEnabled && (!staged || row.Type != WorkType.Capture))
            .ToDictionary(row => row.Type);
        bool changed = false;
        var cadence = new List<ScheduleDeclaration>();
        foreach (var row in pipeline.Schedules)
        {
            bool requested = missing.Remove(row.Type);
            bool isEnabled = !(staged && row.Type == WorkType.Capture) && (row.IsEnabled || (requested && row.TurnedOffAtUtc is null));
            changed |= isEnabled != row.IsEnabled;
            cadence.Add(Declare(row, isEnabled));
        }
        cadence.AddRange(missing.Values);
        return changed || missing.Count > 0 ? cadence : null;
    }

    private static ScheduleDeclaration Declare(ScheduleModel row, bool isEnabled) => new()
    {
        Type = row.Type, ModeType = row.ModeType, Every = row.Every, MaxEvery = row.MaxEvery, Cron = row.Cron,
        TimeZone = row.TimeZone, Window = row.Window, IsEnabled = isEnabled, Stage = row.Stage,
    };
}
