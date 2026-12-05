using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Selects collection activity consistently for the console and its consumer fakes.</summary>
public static class PostSourceCollectionSelection
{
    /// <summary>Tells whether work contributes to collection or processing activity.</summary>
    public static bool IsCollection(WorkKind kind) =>
        kind is WorkKind.Capture or WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture or WorkKind.PostContentProcessing;

    /// <summary>Gets the work that captures post details: <see cref="WorkKind.Capture"/>, which discovers and then
    /// captures each item, and <see cref="WorkKind.PostFollowUpCapture"/>, which captures the pending listings of the discovery
    /// index. Only these runs cover a source's posts: <see cref="WorkKind.PostPreviewCapture"/> pages through the listing without
    /// the details, and <see cref="WorkKind.PostContentProcessing"/> works on posts already stored. A source's last Post FollowUp Capture and last
    /// successful Post FollowUp Capture are the newest of these runs.</summary>
    public static IReadOnlySet<WorkKind> DetailsKinds { get; } = new HashSet<WorkKind> { WorkKind.Capture, WorkKind.PostFollowUpCapture };

    /// <summary>Tells whether work captures post details, as <see cref="DetailsKinds"/> holds.</summary>
    public static bool IsDetailsRun(WorkKind kind) => DetailsKinds.Contains(kind);

    /// <summary>Tells whether a run succeeded: it completed, or ended early as partial and still stored what it found.
    /// Queued, running, failed, cancelled and interrupted runs did not.</summary>
    public static bool IsSuccessful(RunStatus status) => status is RunStatus.Completed or RunStatus.Partial;

    /// <summary>Tells whether the source may execute collection work: active, open or granted, and turned on by the instance.</summary>
    public static bool CanRead(PostSourceModel source) => source.State == PostSourceState.Active && source.IsTurnedOn
        && source.Permission is PostSourcePermission.Open or PostSourcePermission.Granted;

    /// <summary>Gets enabled automatic collection schedules, excluding individually disabled stages.</summary>
    public static IEnumerable<ScheduleModel> Automatic(PipelineModel pipeline) => pipeline.Schedules
        .Where(schedule => IsCollection(schedule.Kind) && schedule.IsEnabled
            && schedule.Mode != ScheduleMode.Manual && schedule.Stage?.IsDisabled != true);

    /// <summary>Gets the section's manual action: its legacy capture path, else the saved Post FollowUp Capture stage, discovery,
    /// or processing. Turning automation off does not disable an otherwise enabled manual stage.</summary>
    public static WorkKind? ManualKind(PipelineModel pipeline)
    {
        if (pipeline.State != PipelineState.Active)
            return null;
        if (pipeline.Schedules.Any(schedule => schedule.Kind == WorkKind.Capture && schedule.IsEnabled))
            return WorkKind.Capture;

        foreach (var kind in new[] { WorkKind.PostFollowUpCapture, WorkKind.PostPreviewCapture, WorkKind.PostContentProcessing })
            if (pipeline.Schedules.Any(schedule => schedule.Kind == kind && schedule.Stage?.IsDisabled != true))
                return kind;

        return null;
    }
}
