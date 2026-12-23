namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents a declared pipeline with its schedule rows.</summary>
public sealed record PipelineModel
{
    /// <summary>Gets the pipeline's identifier.</summary>
    public required Guid Id { get; init; }


    /// <summary>Gets the source the pipeline collects.</summary>
    public required Guid ContentSourceId { get; init; }

    /// <summary>Gets the pipeline's canonical scope key.</summary>
    /// <remarks>Uses <c>*</c> for the whole source, or the normalized URL with sorted parameters.</remarks>
    public required string ScopeKey { get; init; }

    /// <summary>Gets the scope as declared.</summary>
    public required PipelineScope Scope { get; init; }

    /// <summary>Gets the pipeline's display name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the key of the plan target the pipeline collects; null for one no plan declared.</summary>
    public string? TargetKey { get; init; }

    /// <summary>Gets the pipeline's lifecycle state.</summary>
    public required PipelineStatus Status { get; init; }

    /// <summary>Gets why the pipeline is paused; null unless <see cref="PipelineStatus.Paused"/>.</summary>
    public PipelinePauseReasonType? PauseReasonType { get; init; }

    /// <summary>Gets whether the pipeline keeps running with no subscriber.</summary>
    public required bool IsPinned { get; init; }

    /// <summary>Gets the AI switch.</summary>
    public required AiModeType AiModeType { get; init; }

    /// <summary>Gets the per-run limits.</summary>
    public required PipelineLimits Limits { get; init; }

    /// <summary>Gets the changes to the adapter's steps, by step key.</summary>
    public required IReadOnlyDictionary<string, StepOverride> Steps { get; init; }

    /// <summary>Gets the cadence rows, ordered by work kind.</summary>
    public required IReadOnlyList<ScheduleModel> Schedules { get; init; }

    /// <summary>Gets the turn-off in force, if any: the schedules a failure streak turned off.</summary>
    public PipelineAutoOffModel? AutoOff { get; init; }

    /// <summary>Gets when the pipeline was declared (UTC).</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
