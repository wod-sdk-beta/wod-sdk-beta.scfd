using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents a comparison request for a subscription selector and a post filter.</summary>
public sealed record SelectorDiffRequest
{
    /// <summary>Gets the selector subscription whose current selector is judged.</summary>
    public required Guid SubscriptionId { get; init; }

    /// <summary>Gets the key of the post filter to compare against.</summary>
    public required string FilterKey { get; init; }

    /// <summary>Gets the start of the comparison window, or null to use the operation's default.</summary>
    public DateTimeOffset? SinceUtc { get; init; }

    /// <summary>Gets the maximum number of disagreements to list.</summary>
    public int Limit { get; init; } = 50;

    /// <summary>Gets whether to list disagreements at all; false answers with the counts alone.</summary>
    public bool ShouldIncludeItems { get; init; } = true;

    /// <summary>Gets whether the list also names the posts the selector cannot judge yet.</summary>
    public bool ShouldIncludePending { get; init; }
}

/// <summary>Represents the counts and the disagreements of a selector subscription set against a filter.</summary>
/// <remarks>Each post is in one count, <see cref="Unextracted"/> aside; <see cref="Posts"/> is their sum.</remarks>
public sealed record SelectorDiffModel
{
    /// <summary>Gets the subscription's name.</summary>
    public required string Subscription { get; init; }

    /// <summary>Gets the version of the selector that was judged.</summary>
    public required int SelectorVersion { get; init; }

    /// <summary>Gets the key of the filter compared against.</summary>
    public required string FilterKey { get; init; }

    /// <summary>Gets the earliest last change of the posts compared.</summary>
    public required DateTimeOffset SinceUtc { get; init; }

    /// <summary>Gets how many posts changed since <see cref="SinceUtc"/>, merged and purged ones aside.</summary>
    public int Posts { get; init; }

    /// <summary>Gets how many posts the selector's sources admit no link of; neither side delivers them.</summary>
    public int OutOfScope { get; init; }

    /// <summary>Gets how many posts both the selector and the filter pass.</summary>
    public int Both { get; init; }

    /// <summary>Gets how many posts the filter passes and the selector refuses.</summary>
    public int FilterOnly { get; init; }

    /// <summary>Gets how many posts the selector passes and the filter refuses.</summary>
    public int SelectorOnly { get; init; }

    /// <summary>Gets how many events and listings the selector passes go out unextracted, as no operator asked.</summary>
    public int Unextracted { get; init; }

    /// <summary>Gets how many posts both refuse.</summary>
    public int Neither { get; init; }

    /// <summary>Gets how many in-scope posts the selector cannot judge yet; they wait for their tags.</summary>
    public int Pending { get; init; }

    /// <summary>Gets how many posts the selector judged and the filter could not, because the filter failed.</summary>
    public int FilterUndecided { get; init; }

    /// <summary>Gets the disagreements: filter-only, selector-only, then pending, each in post id order.</summary>
    public IReadOnlyList<SelectorDiffItem> Items { get; init; } = [];
}

/// <summary>Represents a post the selector and the filter treat differently, or the selector cannot judge.</summary>
public sealed record SelectorDiffItem
{
    /// <summary>Gets the post.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the source of the post's context link, or null when unknown.</summary>
    /// <remarks>The source is represented by its key.</remarks>
    public string? ContentSource { get; init; }

    /// <summary>Gets a redacted excerpt of the post's title.</summary>
    public string? Title { get; init; }

    /// <summary>Gets a redacted excerpt of the English title, or null when unavailable.</summary>
    public string? TitleEn { get; init; }

    /// <summary>Gets the filter's verdict: <c>yes</c>, <c>no</c> or <c>undecided</c>.</summary>
    public required string Filter { get; init; }

    /// <summary>Gets the selector's verdict.</summary>
    public required SelectorVerdictType SelectorVerdictType { get; init; }

    /// <summary>Gets the clauses behind the selector's verdict.</summary>
    public IReadOnlyList<string> Clauses { get; init; } = [];

    /// <summary>Gets the subject type the Layer 1 answer gave, or null when it gave none.</summary>
    public string? SubjectType { get; init; }

    /// <summary>Gets the post's most specific domain nodes.</summary>
    public IReadOnlyList<string> Domains { get; init; } = [];

    /// <summary>Gets the post's topics.</summary>
    public IReadOnlyList<string> Topics { get; init; } = [];

    /// <summary>Gets the timeframe the Layer 1 answer gave, or null when it gave none.</summary>
    public string? Timeframe { get; init; }
}

/// <summary>Represents what a selector says of one post's current revision and what its log holds of it.</summary>
public sealed record SelectorExplainModel
{
    /// <summary>Gets the post.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the revision judged: the post's current one.</summary>
    public required int Revision { get; init; }

    /// <summary>Gets what the subscription's log holds of the post, from its newest content record.</summary>
    public required PostHoldStatus HeldStatus { get; init; }

    /// <summary>Gets the selector's verdict on the current revision.</summary>
    public required SelectorVerdictType VerdictType { get; init; }

    /// <summary>Gets the clauses behind the verdict.</summary>
    public IReadOnlyList<string> Clauses { get; init; } = [];

    /// <summary>Gets the merged context an event of this revision would carry in its payload.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the subject type the Layer 1 answer gave, or null when it gave none.</summary>
    public string? SubjectType { get; init; }

    /// <summary>Gets the post's most specific domain nodes.</summary>
    public IReadOnlyList<string> Domains { get; init; } = [];

    /// <summary>Gets the post's topics.</summary>
    public IReadOnlyList<string> Topics { get; init; } = [];
}

/// <summary>Represents a request to carry other subscriptions' posts into a selector subscription's log.</summary>
public sealed record SelectorAdoptRequest
{
    /// <summary>Gets the active selector subscription that adopts the posts.</summary>
    public required Guid IntoSubscriptionId { get; init; }

    /// <summary>Gets the identifiers of the subscriptions whose delivered posts are adopted.</summary>
    public required IReadOnlyList<Guid> FromSubscriptionIds { get; init; }

    /// <summary>Gets whether to count what would be written and roll it back.</summary>
    public bool IsDryRun { get; init; }
}

/// <summary>Represents what an adoption considered and wrote.</summary>
/// <remarks>A second run writes nothing: held posts count in <see cref="AlreadyHeld"/>, pending ones recount.</remarks>
public sealed record SelectorAdoptModel
{
    /// <summary>Gets how many live or suspect posts a source subscription holds whose newest record is no unmatch.</summary>
    public int Considered { get; init; }

    /// <summary>Gets how many of those the adopter's log already holds a record of; they are left alone.</summary>
    public int AlreadyHeld { get; init; }

    /// <summary>Gets how many the selector refuses: each got <c>post.unmatched</c>, so a consumer drops it.</summary>
    public int Unmatched { get; init; }

    /// <summary>Gets how many the selector passes: each got a <c>post.new</c>.</summary>
    public int New { get; init; }

    /// <summary>Gets how many the selector cannot judge yet; they get nothing until their tags arrive.</summary>
    public int Pending { get; init; }

    /// <summary>Gets whether the counts come from a dry run that was rolled back.</summary>
    public bool IsDryRun { get; init; }
}
