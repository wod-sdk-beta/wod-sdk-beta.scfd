namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents a request to preview matches for a subscription selector.</summary>
public sealed record SubscriptionPreviewRequest
{
    /// <summary>Gets the tenant for the preview.</summary>
    public required Guid TenantId { get; init; }


    /// <summary>Gets the selector to judge, saved or not.</summary>
    public required SubscriptionSelector Selector { get; init; }

    /// <summary>Gets the consumer schema to use for the preview.</summary>
    public string? Schema { get; init; }

    /// <summary>Gets the start of the window of changed posts.</summary>
    public DateTimeOffset? SinceUtc { get; init; }

    /// <summary>Gets the requested number of sample matches, 0 to 50.</summary>
    public int Samples { get; init; } = 20;
}

/// <summary>Represents what a selector would deliver over a window.</summary>
public sealed record SubscriptionPreviewModel
{
    /// <summary>Gets the window's start as judged.</summary>
    public required DateTimeOffset SinceUtc { get; init; }

    /// <summary>Gets how many live and suspect posts the window held.</summary>
    public int Considered { get; init; }

    /// <summary>Gets how many of them carry a Layer 1 answer.</summary>
    public int Tagged { get; init; }

    /// <summary>Gets how many posts the selector matches.</summary>
    public int Matched { get; init; }

    /// <summary>Gets how many matched events and listings go out unextracted, as no operator asked for them.</summary>
    public int Unextracted { get; init; }

    /// <summary>Gets how many posts the selector refuses.</summary>
    public int NoMatch { get; init; }

    /// <summary>Gets how many posts the selector cannot judge yet.</summary>
    public int Pending { get; init; }

    /// <summary>Gets whether the window held more posts than were judged.</summary>
    public bool IsTruncated { get; init; }

    /// <summary>Gets the counts per source of each post's context link.</summary>
    public IReadOnlyList<PreviewContentSourceCount> ContentSources { get; init; } = [];

    /// <summary>Gets what each clause adds or removes.</summary>
    public IReadOnlyList<PreviewClauseCount> Clauses { get; init; } = [];

    /// <summary>Gets the newest matching posts.</summary>
    public IReadOnlyList<PreviewPost> Samples { get; init; } = [];

    /// <summary>Gets the newest refused posts that one relaxation of the selector would admit.</summary>
    public IReadOnlyList<PreviewPost> NearMisses { get; init; } = [];
}

/// <summary>Represents a source's share of a preview.</summary>
public sealed record PreviewContentSourceCount
{
    /// <summary>Gets the source.</summary>
    public required Guid ContentSourceId { get; init; }

    /// <summary>Gets the source's display name.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the source's publisher.</summary>
    public Guid? ContentPublisherId { get; init; }

    /// <summary>Gets how many posts came through this source.</summary>
    public int Considered { get; init; }

    /// <summary>Gets how many of them match.</summary>
    public int Matched { get; init; }

    /// <summary>Gets how many of them are pending.</summary>
    public int Pending { get; init; }
}

/// <summary>Represents what one clause changes in a preview.</summary>
public sealed record PreviewClauseCount
{
    /// <summary>Gets the clause, such as <c>domain:style-fashion</c> or <c>except:style-fashion/beauty</c>.</summary>
    public required string Clause { get; init; }

    /// <summary>Gets how many matched posts stop matching when this subject clause alone is removed.</summary>
    public int Adds { get; init; }

    /// <summary>Gets how many posts match once this exclusion alone is removed.</summary>
    public int Removes { get; init; }
}

/// <summary>Represents one post a preview names.</summary>
public sealed record PreviewPost
{
    /// <summary>Gets the post.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the revision that was judged.</summary>
    public required int Revision { get; init; }

    /// <summary>Gets the title as the source gave it.</summary>
    public string? Title { get; init; }

    /// <summary>Gets SCFD's English title from the Layer 1 answer.</summary>
    public string? TitleEn { get; init; }

    /// <summary>Gets the verdict.</summary>
    public required SelectorVerdictType VerdictType { get; init; }

    /// <summary>Gets the clauses behind the verdict, or for a near miss the relaxation that admits it.</summary>
    public IReadOnlyList<string> Clauses { get; init; } = [];

    /// <summary>Gets when the post last changed (UTC).</summary>
    public required DateTimeOffset LastUpdatedAtUtc { get; init; }
}
