namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents one change to a subject in its container's change feed: what changed, the subject as it then was
/// and, for an occurrence, its state after and before.</summary>
/// <remarks>The feed is at least once with no global order beyond the log's; a consumer deduplicates on
/// <see cref="EventId"/> and, to rebuild a subject, reads it again with <c>GetAsync</c>. It never carries post text.</remarks>
public sealed record SubjectEvent
{
    /// <summary>Gets the event's id, stable across replays.</summary>
    public required Guid EventId { get; init; }

    /// <summary>Gets the event's type, one of <see cref="SubjectEventTypes"/>.</summary>
    public required string Type { get; init; }

    /// <summary>Gets when the change happened (UTC).</summary>
    public required DateTimeOffset OccurredAtUtc { get; init; }

    /// <summary>Gets the container whose feed holds the event.</summary>
    public required Guid ContainerId { get; init; }

    /// <summary>Gets the subject that changed.</summary>
    public required Guid SubjectId { get; init; }

    /// <summary>Gets its type, one of <see cref="SubjectTypes"/>.</summary>
    public required string SubjectType { get; init; }

    /// <summary>Gets its canonical name at the time.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its primary taxonomy node at the time.</summary>
    public string? PrimaryDomain { get; init; }

    /// <summary>Gets its status at the time.</summary>
    public required string Status { get; init; }

    /// <summary>Gets its cadence at the time.</summary>
    public required string Cadence { get; init; }

    /// <summary>Gets the occurrence an <c>occurrence.*</c> event is about.</summary>
    public Guid? OccurrenceId { get; init; }

    /// <summary>Gets the occurrence's state after the change; for <c>occurrence.removed</c>, its last state.</summary>
    public OccurrenceModel? Occurrence { get; init; }

    /// <summary>Gets the occurrence's state before an <c>occurrence.changed</c> or <c>occurrence.confirmed</c>.</summary>
    public OccurrenceModel? Previous { get; init; }

    /// <summary>Gets what changed: <c>dates</c>, <c>status</c> or <c>place</c> of an occurrence; <c>status</c>,
    /// <c>cadence</c> or <c>price</c> of a subject.</summary>
    public IReadOnlyList<string> Changes { get; init; } = [];

    /// <summary>Gets the subject a merge folded this one into, or the one a split keeps it apart from.</summary>
    public Guid? RelatedSubjectId { get; init; }

    /// <summary>Gets the predicted occurrence an <c>occurrence.predicted</c> replaces.</summary>
    public Guid? ReplacesOccurrenceId { get; init; }

    /// <summary>Gets the post whose resolution made the change; null for an operator's merge or split.</summary>
    public Guid? PostId { get; init; }
}
