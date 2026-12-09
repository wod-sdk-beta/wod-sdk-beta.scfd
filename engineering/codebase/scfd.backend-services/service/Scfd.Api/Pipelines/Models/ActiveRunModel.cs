namespace Scfd.Api.Pipelines.Models;

/// <summary>Represents a queued, running or paused run.</summary>
internal sealed record ActiveRunModel
{
    /// <summary>Gets the run.</summary>
    public required Guid RunId { get; init; }

    /// <summary>Gets the pipeline the run belongs to.</summary>
    public required Guid PipelineId { get; init; }

    /// <summary>Gets the run's work type.</summary>
    /// <remarks>An unrecognized type retains its stored text.</remarks>
    public required string Type { get; init; }

    /// <summary>Gets the run's status as stored.</summary>
    public required string Status { get; init; }

    /// <summary>Gets what queued the run, as stored.</summary>
    public required string TriggerType { get; init; }

    /// <summary>Gets when the run was queued.</summary>
    public required DateTimeOffset QueuedAt { get; init; }

    /// <summary>Gets when the run started, or null while it waits.</summary>
    public required DateTimeOffset? StartedAt { get; init; }
}
