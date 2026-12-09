using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents one occurrence on a calendar, with the event it belongs to.</summary>
public sealed record SubjectCalendarEntryModel
{
    /// <summary>Gets the subject's id.</summary>
    public required Guid SubjectId { get; init; }

    /// <summary>Gets its type.</summary>
    public required SubjectType SubjectType { get; init; }

    /// <summary>Gets its canonical English name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets its primary taxonomy node.</summary>
    public string? PrimaryDomain { get; init; }

    /// <summary>Gets how often it runs.</summary>
    public required CadenceType CadenceType { get; init; }

    /// <summary>Gets the occurrence; <see cref="OccurrenceModel.IsPredicted"/> marks one no source has announced yet.</summary>
    public required OccurrenceModel Occurrence { get; init; }

    /// <summary>Gets how many surviving posts are about the occurrence.</summary>
    public long Posts { get; init; }
}
