using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Represents what one post states about its event: its runs, their place and their status.</summary>
/// <param name="PostId">The post.</param>
/// <param name="OccurrenceId">The run the post is bound to, if any.</param>
/// <param name="Role">The post's role.</param>
/// <param name="Answer">The post's answer; none when it cannot be read.</param>
internal sealed record EventStatement(Guid PostId, Guid? OccurrenceId, string Role, ExtractEventAnswer? Answer)
{
    /// <summary>Gets the dates the post states.</summary>
    internal IReadOnlyList<EventSpan> Spans { get; } = SubjectResolver.Spans(Answer?.Occurrences);

    /// <summary>Gets the place the post states; none from a post that only mentions the event.</summary>
    internal JsonObject? Place { get; } = Role is "announcement" or "update" or "report" ? SubjectResolver.PlaceOf(Answer?.Place) : null;

    /// <summary>Gets the status the post states in its role, if any.</summary>
    internal OccurrenceStatus? Status { get; } = Role switch
    {
        "announcement" when Answer is { Status: not EventStatus.Unsure } answer => SubjectResolver.Status(answer.Status),
        "update" when Answer?.Relation?.Status is RelationStatus.Cancelled => OccurrenceStatus.Cancelled,
        "update" when Answer?.Relation?.Status is RelationStatus.Postponed => OccurrenceStatus.Postponed,
        "report" => OccurrenceStatus.Held,
        _ => null,
    };

    /// <summary>Gets the year of the edition the post names, if any.</summary>
    internal int? EditionYear { get; } = SubjectNames.Year(Answer?.EditionLabel);

    /// <summary>Whether the post is an update that gives a run new dates.</summary>
    internal bool IsMoving => HasUpdate(SubjectPostUpdateType.Dates) || Role == "update" && Status == OccurrenceStatus.Postponed;

    /// <summary>Whether the post is an update that lists this kind of change.</summary>
    internal bool HasUpdate(SubjectPostUpdateType type) => Role == "update" && Answer?.Relation?.Updates?.Contains(type) == true;
}

/// <summary>Represents the resolving post's statement beside those of the event's other live posts.</summary>
/// <param name="Current">What the post states now.</param>
/// <param name="Previous">What its earlier text stated; none for a post new to the event or an unchanged text.</param>
/// <param name="IsBound">Whether the post was already bound to the event.</param>
/// <param name="IsRepeat">Whether the event was already resolved with this very answer.</param>
/// <param name="AwaySince">When the post was merged into another, if that was undone since its last resolution.</param>
/// <param name="Others">The other live posts' statements, updates first, then the latest bound first.</param>
internal sealed record EventStatements(EventStatement Current, EventStatement? Previous, bool IsBound, bool IsRepeat,
    DateTimeOffset? AwaySince, IReadOnlyList<EventStatement> Others)
{
    /// <summary>Gets every live statement, the resolving post's first.</summary>
    internal IEnumerable<EventStatement> All => Others.Prepend(Current);
}
