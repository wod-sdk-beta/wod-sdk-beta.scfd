using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents one stage in a source section.</summary>
/// <param name="Type">The stage's work kind.</param>
/// <param name="IsAvailable">Whether the source section can run this stage.</param>
/// <param name="Schedule">The saved schedule, if configured.</param>
/// <param name="Options">The effective batch and filter settings.</param>
/// <param name="Pending">The number of open checkpoint pages, or of discoveries queued for a details capture
/// (<c>detail_state</c> <c>pending</c>), when counted.</param>
/// <param name="Failed">The number of discoveries whose details capture failed (<c>detail_state</c> <c>failed</c>, the
/// parked ones included) on the Post FollowUp Capture stage; null on the other stages.</param>
/// <param name="Runs">Recent runs of this stage, latest first.</param>
public sealed record PipelineStageModel(WorkType Type, bool IsAvailable, ScheduleModel? Schedule,
    PipelineStageOptions Options, long? Pending, long? Failed, IReadOnlyList<RunModel> Runs)
{
    /// <summary>Gets the published entry link for discovery.</summary>
    public PostSourceSectionDefinition? Catalog { get; init; }

    /// <summary>Gets the configured processor choices for a Post Content Processing stage.</summary>
    public IReadOnlyList<string> ProcessorKeys { get; init; } = [];

    /// <summary>Gets the console name of each key in <see cref="ProcessorKeys"/>.</summary>
    public IReadOnlyDictionary<string, string> ProcessorLabels { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the operations in the stage's current execution plan.</summary>
    public IReadOnlyList<string> OperationKeys { get; init; } = [];

    /// <summary>Why the selected processor cannot run yet; settings remain editable.</summary>
    public string? ReadinessError { get; init; }
}
