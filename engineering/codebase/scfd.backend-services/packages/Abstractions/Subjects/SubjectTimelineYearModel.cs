namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents one year of a subject's timeline.</summary>
public sealed record SubjectTimelineYearModel
{
    /// <summary>Gets the year.</summary>
    public required int Year { get; init; }

    /// <summary>Gets the occurrences with a day in that year, earliest first; a predicted one is marked.</summary>
    public required IReadOnlyList<OccurrenceModel> Occurrences { get; init; }

    /// <summary>Gets how many surviving posts are about that year or an occurrence in it.</summary>
    public long Posts { get; init; }
}
