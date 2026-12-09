using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module;

internal static class ScheduleProvisioning
{
    /// <summary>Enables profile cadences while keeping the section's staged path and operator settings.
    /// An existing capture row on a staged section is kept disabled so it can be reused later.
    /// A pipeline whose schedules were turned off automatically (<see cref="PipelineModel.AutoOff"/>) gets none: it returns null
    /// and stays as it is until an operator turns a row back on.</summary>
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
            bool isEnabled = !(staged && row.Type == WorkType.Capture) && (row.IsEnabled || requested);
            changed |= isEnabled != row.IsEnabled;
            cadence.Add(new()
            {
                Type = row.Type, ModeType = row.ModeType, Every = row.Every, MaxEvery = row.MaxEvery, Cron = row.Cron,
                TimeZone = row.TimeZone, Window = row.Window, IsEnabled = isEnabled, Stage = row.Stage,
            });
        }
        cadence.AddRange(missing.Values);
        return changed || missing.Count > 0 ? cadence : null;
    }
}
