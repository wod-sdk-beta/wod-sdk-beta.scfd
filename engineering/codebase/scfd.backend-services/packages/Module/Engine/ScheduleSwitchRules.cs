using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Chooses which schedules of a pipeline a product setup may turn on.</summary>
internal static class ScheduleSwitchRules
{
    /// <summary>Lists the asked schedules that are off or missing and that nobody turned off.</summary>
    /// <remarks>None for a pipeline that went off automatically (<c>AutoOff</c>).</remarks>
    /// <param name="pipeline">The pipeline as stored.</param>
    /// <param name="asked">The schedules a setup asks to turn on.</param>
    internal static IReadOnlyList<ScheduleDeclaration> ToTurnOn(PipelineModel pipeline, IReadOnlyList<ScheduleDeclaration> asked)
    {
        if (pipeline.AutoOff is not null)
            return [];

        // A section runs its capture or its stages, never both.
        bool isStaged = pipeline.Schedules.Any(row => row.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
            && row.IsEnabled && row.ModeType != ScheduleModeType.Manual && row.Stage?.IsDisabled is not true);

        return
        [
            .. asked.Where(item => item.IsEnabled && !(isStaged && item.Type == WorkType.Capture)
                && pipeline.Schedules.FirstOrDefault(row => row.Type == item.Type)
                    is not ({ IsEnabled: true } or { TurnedOffAtUtc: not null } or { ModeType: ScheduleModeType.Manual })),
        ];
    }
}
