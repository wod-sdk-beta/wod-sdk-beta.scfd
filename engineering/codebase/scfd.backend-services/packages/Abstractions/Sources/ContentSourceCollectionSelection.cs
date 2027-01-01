using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Selects collection activity consistently for the console and its consumer fakes.</summary>
public static class ContentSourceCollectionSelection
{
    /// <summary>Tells whether work contributes to collection or processing activity.</summary>
    public static bool IsCollection(WorkType kind)
    {
        return kind is WorkType.Capture or WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing;
    }

    /// <summary>Gets the work that captures post details: <c>Capture</c> and <c>PostFollowUpCapture</c>.</summary>
    public static IReadOnlySet<WorkType> DetailsTypes { get; } = new HashSet<WorkType> { WorkType.Capture, WorkType.PostFollowUpCapture };

    /// <summary>Tells whether work captures post details, as <see cref="DetailsTypes"/> holds.</summary>
    public static bool IsDetailsRun(WorkType kind)
    {
        return DetailsTypes.Contains(kind);
    }

    /// <summary>Tells whether a run succeeded: it completed, or ended partial with what it found.</summary>
    public static bool IsSuccessful(RunStatus status)
    {
        return status is RunStatus.Completed or RunStatus.Partial;
    }

    /// <summary>Tells whether the source may run collection work: active and turned on.</summary>
    public static bool CanRead(ContentSourceModel source)
    {
        return source.Status == ContentSourceStatus.Active && source.IsTurnedOn;
    }

    /// <summary>Gets enabled automatic collection schedules, excluding individually disabled stages.</summary>
    public static IEnumerable<ScheduleModel> Automatic(PipelineModel pipeline)
    {
        return pipeline.Schedules
            .Where(schedule => IsCollection(schedule.Type) && schedule.IsEnabled
                && schedule.ModeType != ScheduleModeType.Manual && schedule.Stage?.IsDisabled != true);
    }

    /// <summary>Gets the section's manual action: its legacy capture path, else its saved stage.</summary>
    public static WorkType? ManualKind(PipelineModel pipeline)
    {
        if (pipeline.Status != PipelineStatus.Active)
            return null;
        if (pipeline.Schedules.Any(schedule => schedule.Type == WorkType.Capture && schedule.IsEnabled))
            return WorkType.Capture;

        foreach (var kind in new[] { WorkType.PostFollowUpCapture, WorkType.PostPreviewCapture, WorkType.PostContentProcessing })
            if (pipeline.Schedules.Any(schedule => schedule.Type == kind && schedule.Stage?.IsDisabled != true))
                return kind;

        return null;
    }
}
