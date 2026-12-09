namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds a source section's stages and the runs that belong to each, as the stage console and the source summary
/// read them.</summary>
public static class PipelineStageKinds
{
    /// <summary>Gets the stages in their console order: Post Preview Capture, Post FollowUp Capture, Post Content Processing.</summary>
    public static IReadOnlyList<WorkType> All { get; } = [WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture, WorkType.PostContentProcessing];

    /// <summary>Returns the stage a run belongs to: each stage owns the runs of its own work kind, and other work (a capture,
    /// a check, a refresh) belongs to no stage.</summary>
    /// <param name="kind">The run's work kind.</param>
    /// <returns>The stage, or null for work outside the stages.</returns>
    public static WorkType? StageOf(WorkType kind) => kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing ? kind : null;
}
