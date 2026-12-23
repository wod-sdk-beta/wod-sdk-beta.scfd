namespace WoD.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents one year a subject has something for: its occurrences and the posts about it.</summary>
public sealed record SubjectYearSummaryModel
{
    /// <summary>Gets the year.</summary>
    public required int Year { get; init; }

    /// <summary>Gets how many real occurrences have a day in that year.</summary>
    public long Occurrences { get; init; }

    /// <summary>Gets whether the year holds the predicted next occurrence.</summary>
    public bool IsPredicted { get; init; }

    /// <summary>Gets how many surviving posts are about that year or an occurrence in it.</summary>
    public long Posts { get; init; }
}
