using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Tells which schedules of a stored pipeline may be on together, and which a setup may turn on.</summary>
internal static class ScheduleSwitchRules
{
    /// <summary>Tells whether the pipeline collects through its stages, which leaves no room for a capture.</summary>
    /// <param name="pipeline">The pipeline as stored.</param>
    internal static bool IsStaged(PipelineModel pipeline)
    {
        return pipeline.Schedules.Any(row => row.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
            && row.IsEnabled && row.ModeType != ScheduleModeType.Manual && row.Stage?.IsDisabled is not true);
    }

    /// <summary>Lists the asked schedules that are off or missing and that nobody turned off.</summary>
    /// <remarks>None for a pipeline that went off automatically (<c>AutoOff</c>).</remarks>
    /// <param name="pipeline">The pipeline as stored.</param>
    /// <param name="asked">The schedules a setup asks to turn on.</param>
    internal static IReadOnlyList<ScheduleDeclaration> ToTurnOn(PipelineModel pipeline, IReadOnlyList<ScheduleDeclaration> asked)
    {
        if (pipeline.AutoOff is not null)
            return [];

        // A section runs its capture or its stages, never both.
        bool isStaged = IsStaged(pipeline);

        return
        [
            .. asked.Where(item => item.IsEnabled && !(isStaged && item.Type == WorkType.Capture)
                && pipeline.Schedules.FirstOrDefault(row => row.Type == item.Type)
                    is not ({ IsEnabled: true } or { TurnedOffAtUtc: not null } or { ModeType: ScheduleModeType.Manual })),
        ];
    }
}
