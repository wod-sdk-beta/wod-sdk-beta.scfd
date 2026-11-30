using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Represents one thing on a source that needs the operator, as <see cref="SourceSummaryRules.Attention"/> finds it.</summary>
public sealed record SourceAttentionModel
{
    /// <summary>Gets what needs the operator.</summary>
    public required SourceAttentionKind Kind { get; init; }

    /// <summary>Gets how much it weighs.</summary>
    public required SourceAttentionSeverity Severity { get; init; }

    /// <summary>Gets the section it concerns; null for the whole source.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets the stage it concerns; null for the whole source.</summary>
    public WorkKind? StageKind { get; init; }

    /// <summary>Gets when the problem happened or was last seen (UTC); null when no moment is known.</summary>
    public DateTimeOffset? At { get; init; }

    /// <summary>Gets how many: the failures in a row, the waiting items or the runs needing attention.</summary>
    public int? Count { get; init; }

    /// <summary>Gets why: the host's pause reason, or the refusal's fetch outcome.</summary>
    public string? Reason { get; init; }
}
