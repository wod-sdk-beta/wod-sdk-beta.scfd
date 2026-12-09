namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents a change to a subscription's selector.</summary>
public sealed record SelectorUpdate
{
    /// <summary>Gets the replacement selector.</summary>
    public required SubscriptionSelector Selector { get; init; }

    /// <summary>Gets the start of the window for re-evaluating changed posts.</summary>
    public DateTimeOffset? WindowSinceUtc { get; init; }

    /// <summary>Gets the identity of the person or service responsible for the change.</summary>
    public string? UpdatedBy { get; init; }
}

/// <summary>Represents what a selector change did: the subscription as it stands and what the change window wrote.</summary>
public sealed record SelectorUpdateModel
{
    /// <summary>Gets the subscription after the change.</summary>
    public required SubscriptionModel Subscription { get; init; }

    /// <summary>Gets whether the selector differed from the stored one; false means nothing was written.</summary>
    public required bool IsUpdated { get; init; }

    /// <summary>Gets the lower bound of the window that was re-judged; null when nothing changed.</summary>
    public DateTimeOffset? WindowSinceUtc { get; init; }

    /// <summary>Gets how many posts the window re-judged.</summary>
    public int Considered { get; init; }

    /// <summary>Gets how many posts entered the log as <c>post.new</c>.</summary>
    public int NewMatches { get; init; }

    /// <summary>Gets how many held posts left it as <c>post.unmatched</c>.</summary>
    public int Unmatched { get; init; }

    /// <summary>Gets how many unmatched posts came back as <c>post.changed</c>.</summary>
    public int Rematched { get; init; }

    /// <summary>Gets how many posts the selector could not judge yet.</summary>
    public int Pending { get; init; }
}

/// <summary>Represents a requested subscription state.</summary>
public sealed record SubscriptionStateUpdate
{
    /// <summary>Gets the requested state.</summary>
    public required SubscriptionStatus Status { get; init; }
}
