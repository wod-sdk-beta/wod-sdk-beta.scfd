namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Holds a source section's stages and which runs belong to each.</summary>
public static class PipelineStageKinds
{
    /// <summary>Gets the stages in console order.</summary>
    public static IReadOnlyList<WorkType> All { get; } = [WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture, WorkType.PostContentProcessing];

    /// <summary>Returns the stage a run belongs to; work outside the stages has none.</summary>
    /// <param name="kind">The run's work kind.</param>
    /// <returns>The stage, or null for work outside the stages.</returns>
    public static WorkType? StageOf(WorkType kind)
    {
        return kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing ? kind : null;
    }
}
