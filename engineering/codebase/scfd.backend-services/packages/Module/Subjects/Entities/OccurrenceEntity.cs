using System.Text.Json.Nodes;
using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;

/// <summary>Represents one occurrence of a subject: a run of an event or an edition, with its dates, status, place and history.</summary>
internal sealed record OccurrenceEntity : IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <summary>Gets or sets the subject the occurrence belongs to.</summary>
    public required Guid SubjectId { get; set; }

    /// <summary>Gets or sets the occurrence's label, usually its edition or year.</summary>
    public required string Label { get; set; }

    /// <summary>Gets or sets the first day.</summary>
    public required DateOnly Starts { get; set; }

    /// <summary>Gets or sets the last day, when the occurrence states one.</summary>
    public DateOnly? Ends { get; set; }

    /// <summary>Gets or sets how precise the dates are: year, month or day.</summary>
    public required string Precision { get; set; }

    /// <summary>Gets or sets whether a source stated the dates or they are estimated.</summary>
    public required string Certainty { get; set; }

    /// <summary>Gets or sets whether the occurrence is a prediction from the event's cadence.</summary>
    public bool IsPredicted { get; set; }

    /// <summary>Gets or sets the occurrence's status.</summary>
    public OccurrenceStatus Status { get; set; } = OccurrenceStatus.Scheduled;

    /// <summary>Gets or sets where the occurrence takes place, when known.</summary>
    public JsonObject? Place { get; set; }

    /// <summary>Gets or sets the changes made to the occurrence, each with the post that made it.</summary>
    public JsonArray History { get; set; } = new();

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }
}
