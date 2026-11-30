namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds a source section's stages and the runs that belong to each, as the stage console and the source summary
/// read them.</summary>
public static class PipelineStageKinds
{
    /// <summary>Gets the stages in their console order: Post Preview Capture, Post FollowUp Capture, Post Content Processing.</summary>
    public static IReadOnlyList<WorkKind> All { get; } = [WorkKind.PostPreviewCapture, WorkKind.PostFollowUpCapture, WorkKind.PostContentProcessing];

    /// <summary>Returns the stage a run belongs to: each stage owns the runs of its own work kind, and other work (a capture,
    /// a check, a refresh) belongs to no stage.</summary>
    /// <param name="kind">The run's work kind.</param>
    /// <returns>The stage, or null for work outside the stages.</returns>
    public static WorkKind? StageOf(WorkKind kind) => kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture or WorkKind.PostContentProcessing ? kind : null;
}
