namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents one year of a subject's timeline.</summary>
public sealed record SubjectTimelineYearModel
{
    /// <summary>Gets the year.</summary>
    public required int Year { get; init; }

    /// <summary>Gets the occurrences starting that year, earliest first; a predicted one is marked.</summary>
    public required IReadOnlyList<OccurrenceModel> Occurrences { get; init; }

    /// <summary>Gets how many surviving posts are about that year (<see cref="SubjectPostModel.Year"/>).</summary>
    public long Posts { get; init; }
}
