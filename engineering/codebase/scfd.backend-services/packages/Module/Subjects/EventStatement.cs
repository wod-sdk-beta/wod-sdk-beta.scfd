using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Represents what one post states about its event: its runs, their place and their status.</summary>
/// <param name="PostId">The post.</param>
/// <param name="OccurrenceId">The run the post is bound to, if any.</param>
/// <param name="Role">The post's role.</param>
/// <param name="Answer">The post's answer; none when it cannot be read.</param>
/// <param name="ToldAt">When the post told this, whenever it was answered.</param>
/// <param name="Previous">What the post told before it was edited, if it was.</param>
internal sealed record EventStatement(
    Guid PostId,
    Guid? OccurrenceId,
    string Role,
    ExtractEventAnswer? Answer,
    DateTimeOffset ToldAt,
    EventStatement? Previous)
{
    /// <summary>Gets the dates the post states.</summary>
    internal IReadOnlyList<EventSpan> Spans { get; } = EventSpans.Read(Answer?.Occurrences);

    /// <summary>Gets the place the post states; none from a post that only mentions the event.</summary>
    internal JsonObject? Place { get; } = Role is "announcement" or "update" or "report" ? EventAnswerMapper.Place(Answer?.Place) : null;

    /// <summary>Gets the status the post states in its role, if any.</summary>
    internal OccurrenceStatus? Status { get; } = Role switch
    {
        "announcement" when Answer is { Status: not EventStatus.Unsure } answer => EventAnswerMapper.Status(answer.Status),
        "update" when Answer?.Relation?.Status is RelationStatus.Cancelled => OccurrenceStatus.Cancelled,
        "update" when Answer?.Relation?.Status is RelationStatus.Postponed => OccurrenceStatus.Postponed,
        "report" => OccurrenceStatus.Held,
        _ => null,
    };

    /// <summary>Gets the year of the edition the post names, if any.</summary>
    internal int? EditionYear { get; } = SubjectNames.Year(Answer?.EditionLabel);

    /// <summary>Gets whether an undone merge gave the post back and the event was not told with it since.</summary>
    internal bool WasAway { get; init; }

    /// <summary>Gets the day the post told this.</summary>
    internal DateOnly ToldOn => DateOnly.FromDateTime(ToldAt.UtcDateTime);

    /// <summary>Gets the statement's place in the order the event's posts told theirs.</summary>
    internal (DateTimeOffset, bool, Guid) Order => (ToldAt, Role == "update", PostId);

    /// <summary>Gets how early a statement is asked for a value no other holds: last update, then first post.</summary>
    internal (bool, long) Rank => Role == "update" ? (false, -ToldAt.UtcTicks) : (true, ToldAt.UtcTicks);

    /// <summary>Whether the post is an update that gives a run new dates.</summary>
    internal bool IsMoving => HasUpdate(SubjectPostUpdateType.Dates) || Role == "update" && Status == OccurrenceStatus.Postponed;

    /// <summary>Whether the post is an update that lists this kind of change.</summary>
    internal bool HasUpdate(SubjectPostUpdateType type)
    {
        return Role == "update" && Answer?.Relation?.Updates?.Contains(type) == true;
    }

    /// <summary>Whether the post told this after another told its own.</summary>
    internal bool IsAfter(EventStatement other)
    {
        return Order.CompareTo(other.Order) > 0;
    }

    /// <summary>Returns when a post told its text: at its edit, else on its post date or when it was first seen.</summary>
    /// <remarks>Of posts dated the same day, an announcement comes first.</remarks>
    internal static DateTimeOffset TellingTime(
        string role,
        DateTimeOffset firstSeenAt,
        string? postedAt,
        DateTimeOffset? editedAt)
    {
        var posted = ContentSourcePostDates.Boundary(postedAt, null, end: role != "announcement");

        return editedAt ?? (posted < firstSeenAt ? posted.Value : firstSeenAt);
    }

    /// <summary>Returns what a post tells with its present text.</summary>
    internal static EventStatement Told(
        Guid postId,
        Guid? occurrenceId,
        string role,
        ExtractEventAnswer? answer,
        SubjectTelling telling)
    {
        return new(postId, occurrenceId, role, answer, TellingTime(role, telling.FirstSeenAt, telling.PostedAt, telling.EditedAt), null);
    }

    /// <summary>Returns what a post told with the text it had before, on the post's own date; none without one.</summary>
    internal static EventStatement? ToldEarlier(
        Guid postId,
        Guid? occurrenceId,
        SubjectTelling telling,
        DateTimeOffset firstSeenAt,
        string? postedAt)
    {
        return telling is { EarlierRole: { } role, EarlierJson: { } json }
            ? new(postId, occurrenceId, role, PostExtractionDefinitions.Parse<ExtractEventAnswer>(json), TellingTime(role, firstSeenAt, postedAt, null), null)
            : null;
    }

    /// <summary>Returns the statement with what the post told before it.</summary>
    /// <remarks>A text older than that one is no change of it: the post only shows old words again.</remarks>
    internal EventStatement After(EventStatement? earlier)
    {
        return earlier is null || earlier.IsAfter(this) ? this : this with { Previous = earlier };
    }
}

/// <summary>Represents the resolving post's statement beside those of the event's other live posts.</summary>
/// <param name="Current">What the post states now.</param>
/// <param name="IsBound">Whether the post was already bound to the event.</param>
/// <param name="IsRepeat">Whether the event was already resolved with this very answer.</param>
/// <param name="Others">The other live posts' statements.</param>
internal sealed record EventStatements(
    EventStatement Current,
    bool IsBound,
    bool IsRepeat,
    IReadOnlyList<EventStatement> Others)
{
    /// <summary>Whether a post told later was answered first, this post's text got another answer, or a post is back.</summary>
    internal bool IsOutOfOrder => All.Any(by => by.WasAway)
        || !IsRepeat && (IsBound && Current.Previous is null || Others.Any(by => by.Answer is not null && by.IsAfter(Current)));

    /// <summary>Gets what the resolving post told before its present text, for when every post is told again.</summary>
    internal EventStatement? Earlier { get; init; }

    /// <summary>Gets every live statement, the resolving post's first.</summary>
    internal IEnumerable<EventStatement> All => Others.Prepend(Current);

    /// <summary>Gets the statements told now: the resolving post's unless it repeats, and those of posts given back.</summary>
    internal IEnumerable<EventStatement> ToldNow => All.Where(by => by.WasAway || !IsRepeat && by.PostId == Current.PostId);
}
