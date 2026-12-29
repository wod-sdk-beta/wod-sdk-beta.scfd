namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents the declaration specification of a pipeline.</summary>
public sealed record PipelineDeclaration
{

    /// <summary>Gets the source the pipeline collects.</summary>
    public required Guid ContentSourceId { get; init; }

    /// <summary>Gets the part of the source the pipeline collects; the whole source when null or empty.</summary>
    public PipelineScope? Scope { get; init; }

    /// <summary>Gets the pipeline's display name; null names it after the declared section it follows, if any.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the schedules for the pipeline's work kinds.</summary>
    public IReadOnlyList<ScheduleDeclaration> Schedules { get; init; } = [];

    /// <summary>Gets the changes to the adapter's steps, by step key.</summary>
    public IReadOnlyDictionary<string, StepOverride> Steps { get; init; } = new Dictionary<string, StepOverride>();

    /// <summary>Gets the per-run limits.</summary>
    public PipelineLimits Limits { get; init; } = new();

    /// <summary>Gets the AI switch.</summary>
    public AiModeType AiModeType { get; init; } = AiModeType.Off;

    /// <summary>Gets whether the pipeline keeps running with no subscriber.</summary>
    public bool IsPinned { get; init; }
}
