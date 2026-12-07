using System.Text.Json.Nodes;
using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;

/// <summary>Represents one change the subject change feed records: what happened to a subject or one of its occurrences,
/// and the post whose resolution made it.</summary>
internal sealed record SubjectEventEntity : IEntityWithId<Guid>
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <summary>Gets or sets what happened.</summary>
    public required SubjectEventType Type { get; set; }

    /// <summary>Gets or sets the subject the change concerns.</summary>
    public required Guid SubjectId { get; set; }

    /// <summary>Gets or sets the subject's type.</summary>
    public required string SubjectType { get; set; }

    /// <summary>Gets or sets the subject's primary domain, when it has one.</summary>
    public required string? Domain { get; set; }

    /// <summary>Gets or sets the occurrence the change concerns, when it concerns one.</summary>
    public required Guid? OccurrenceId { get; set; }

    /// <summary>Gets or sets the post whose resolution made the change, when a post did.</summary>
    public required Guid? PostId { get; set; }

    /// <summary>Gets or sets when the change happened.</summary>
    public required DateTimeOffset At { get; set; }

    /// <summary>Gets or sets what the change carries: names, dates, statuses and places, never post text.</summary>
    public required JsonObject Payload { get; set; }
}
