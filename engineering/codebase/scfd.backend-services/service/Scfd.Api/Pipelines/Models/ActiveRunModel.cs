namespace Scfd.Api.Pipelines.Models;

/// <summary>Represents one queued, running or paused run as the <c>pipelines active</c> report reads it from the store.</summary>
internal sealed record ActiveRunModel
{
    /// <summary>Gets the run.</summary>
    public required Guid RunId { get; init; }

    /// <summary>Gets the pipeline the run belongs to.</summary>
    public required Guid PipelineId { get; init; }

    /// <summary>Gets the run's work kind as stored; text naming no kind stays as written.</summary>
    public required string Kind { get; init; }

    /// <summary>Gets the run's status as stored.</summary>
    public required string Status { get; init; }

    /// <summary>Gets what queued the run, as stored.</summary>
    public required string Trigger { get; init; }

    /// <summary>Gets when the run was queued.</summary>
    public required DateTimeOffset QueuedAt { get; init; }

    /// <summary>Gets when the run started, or null while it waits.</summary>
    public required DateTimeOffset? StartedAt { get; init; }
}
