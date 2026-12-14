using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents one thing on a source that needs the operator.</summary>
public sealed record ContentSourceAttentionModel
{
    /// <summary>Gets what needs the operator.</summary>
    public required ContentSourceAttentionType Type { get; init; }

    /// <summary>Gets how much it weighs.</summary>
    public required ContentSourceAttentionSeverityLevel SeverityLevel { get; init; }

    /// <summary>Gets the section it concerns; null for the whole source.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets the stage it concerns; null for the whole source.</summary>
    public WorkType? StageType { get; init; }

    /// <summary>Gets when the problem happened or was last seen (UTC); null when no moment is known.</summary>
    public DateTimeOffset? At { get; init; }

    /// <summary>Gets how many: the failures in a row, the waiting items or the runs needing attention.</summary>
    public int? Count { get; init; }

    /// <summary>Gets why: the host's pause reason, or the refusal's fetch outcome.</summary>
    public FetchOutcomeType? ReasonType { get; init; }
}
