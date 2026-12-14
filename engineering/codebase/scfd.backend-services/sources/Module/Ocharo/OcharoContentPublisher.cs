namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents a content publisher in the Ocharo source inventory.</summary>
public sealed record OcharoContentPublisher
{
    /// <summary>Gets the publisher's key in the inventory.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the publisher's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the publisher's description.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the publisher's shortlist rank.</summary>
    public required int Rank { get; init; }

    /// <summary>Gets the publisher's priority tier.</summary>
    public required string Tier { get; init; }

    /// <summary>Gets the publisher's evidence role, such as organizer, venue or ticket seller.</summary>
    public required string SourceType { get; init; }

    /// <summary>Gets the publisher's geographic and subject coverage.</summary>
    public required string Coverage { get; init; }

    /// <summary>Gets the reason for including the publisher in the shortlist.</summary>
    public required string Rationale { get; init; }

    /// <summary>Gets the publisher's recurring event families.</summary>
    public required IReadOnlyList<string> EventFamilies { get; init; }

    /// <summary>Gets the keys of the upstream publishers.</summary>
    public required IReadOnlyList<string> Aggregates { get; init; }

    /// <summary>Gets the publisher's cataloged channels.</summary>
    public required IReadOnlyList<OcharoContentSourceChannel> Channels { get; init; }
}
