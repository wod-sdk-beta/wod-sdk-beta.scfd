using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

/// <summary>Represents a source post and its relationship to a subject.</summary>
public sealed record SubjectPostModel
{
    /// <summary>Gets the post's id; <c>GET api/posts/{id}</c> reads the post.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the relation's role.</summary>
    public required SubjectRoleType RoleType { get; init; }

    /// <summary>Gets what an <c>update</c> updated: <c>dates</c>, <c>place</c>, <c>price</c>, <c>status</c> and the like.</summary>
    public IReadOnlyList<SubjectPostUpdateType> Updates { get; init; } = [];

    /// <summary>Gets the occurrence the post is about, when it names one.</summary>
    public Guid? OccurrenceId { get; init; }

    /// <summary>Gets the year the post is about: its occurrence's start year, else the year it was posted, else the year
    /// it was first seen.</summary>
    public required int Year { get; init; }

    /// <summary>Gets the post's title, verbatim; null for a channel post without one.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the URL of the link that supplies the post's title.</summary>
    public string? Link { get; init; }

    /// <summary>Gets the source that published that link.</summary>
    public Guid? PostSourceId { get; init; }

    /// <summary>Gets that source's display name, else its handle.</summary>
    public string? PostSource { get; init; }

    /// <summary>Gets when the post was published.</summary>
    /// <remarks>The value retains the precision supplied by the source.</remarks>
    public string? PostedAt { get; init; }

    /// <summary>Gets when SCFD first captured the post.</summary>
    public required DateTimeOffset FirstSeenAtUtc { get; init; }

    /// <summary>Gets when the post was first bound to the subject.</summary>
    public required DateTimeOffset BoundAtUtc { get; init; }
}
