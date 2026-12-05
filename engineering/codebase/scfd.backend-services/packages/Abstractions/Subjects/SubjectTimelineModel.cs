using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents a subject with its occurrences by year: the history of an event and its predicted next run.</summary>
public sealed record SubjectTimelineModel
{
    /// <summary>Gets the subject's id.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the subject asked for when it was merged into this one.</summary>
    public Guid? RequestedId { get; init; }


    /// <summary>Gets its type, one of <see cref="SubjectTypes"/>.</summary>
    public required SubjectType SubjectType { get; init; }

    /// <summary>Gets its canonical English name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the other names sources gave it, in their languages.</summary>
    public IReadOnlyList<string> Aliases { get; init; } = [];

    /// <summary>Gets its primary taxonomy node.</summary>
    public string? PrimaryDomain { get; init; }

    /// <summary>Gets its status: <c>active</c>, or <c>sold</c> or <c>withdrawn</c> for a listing.</summary>
    public required SubjectStatus Status { get; init; }

    /// <summary>Gets how often an event runs.</summary>
    public required Cadence Cadence { get; init; }

    /// <summary>Gets how sure the cadence is, 0 to 1.</summary>
    public decimal CadenceConfidence { get; init; }

    /// <summary>Gets when a post first bound to it.</summary>
    public required DateTimeOffset FirstSeenAtUtc { get; init; }

    /// <summary>Gets when a post last bound to it.</summary>
    public required DateTimeOffset LastSeenAtUtc { get; init; }

    /// <summary>Gets how many surviving posts bind to it.</summary>
    public long Posts { get; init; }

    /// <summary>Gets how many sources published those posts.</summary>
    public long PostSources { get; init; }

    /// <summary>Gets the years it has an occurrence or a bound post in, earliest first.</summary>
    public required IReadOnlyList<SubjectTimelineYearModel> Years { get; init; }
}
