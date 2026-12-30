using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents one stage in a source section.</summary>
/// <param name="Type">The stage's work kind.</param>
/// <param name="IsAvailable">Whether this host can run this stage on the section.</param>
/// <param name="Schedule">The saved schedule, if configured; without a next due time on an unavailable source.</param>
/// <param name="Options">The effective batch and filter settings.</param>
/// <param name="Pending">The open checkpoint pages or discoveries queued for a details capture, when counted.</param>
/// <param name="Failed">The failed details captures, parked included; null outside Post FollowUp Capture.</param>
/// <param name="Runs">Recent runs of this stage, latest first.</param>
public sealed record PipelineStageModel(
    WorkType Type,
    bool IsAvailable,
    ScheduleModel? Schedule,
    PipelineStageOptions Options,
    long? Pending,
    long? Failed,
    IReadOnlyList<RunModel> Runs)
{
    /// <summary>Gets the values the stage's settings accept.</summary>
    public PipelineStageLimits Limits { get; init; } = PipelineStageLimits.Of(Type);

    /// <summary>Gets the published entry link for discovery.</summary>
    public ContentSourceSectionDefinition? Catalog { get; init; }

    /// <summary>Gets the configured processor choices for a Post Content Processing stage.</summary>
    public IReadOnlyList<string> ProcessorKeys { get; init; } = [];

    /// <summary>Gets the console name of each key in <see cref="ProcessorKeys"/>.</summary>
    public IReadOnlyDictionary<string, LocalizedText> ProcessorLabels { get; init; } = new Dictionary<string, LocalizedText>();

    /// <summary>Gets the operations in the stage's current execution plan.</summary>
    public IReadOnlyList<string> OperationKeys { get; init; } = [];

    /// <summary>Why the selected processor cannot run yet; settings remain editable.</summary>
    public LocalizableText? ReadinessError { get; init; }
}
