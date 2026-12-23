namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents a reviewed publisher channel, access route or corroborating link.</summary>
public sealed record OcharoContentSourceChannel
{
    /// <summary>Gets the stable channel ID within its publisher.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the publisher account's display name, when named separately.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Gets the public URL cited by the source review.</summary>
    public required string Url { get; init; }

    /// <summary>Gets the channel's role, such as market announcements or stand enquiry.</summary>
    public required string Role { get; init; }

    /// <summary>Gets the channel's relationship to the publisher.</summary>
    public required string Relationship { get; init; }

    /// <summary>Gets whether the channel is the publisher's primary research reference.</summary>
    public bool Primary { get; init; }

    /// <summary>Gets the channel's review or collection mode.</summary>
    public required string Mode { get; init; }

    /// <summary>Gets the intended collection method.</summary>
    public required string Method { get; init; }

    /// <summary>Gets the source-specific collection and interpretation notes.</summary>
    public required string Plan { get; init; }

    /// <summary>Gets the observed page accessibility when the channel was checked.</summary>
    public string? CheckState { get; init; }

    /// <summary>Gets additional channel context from the source review.</summary>
    public string? Note { get; init; }

    /// <summary>Gets the event family when the channel represents one known family.</summary>
    public string? EventFamily { get; init; }

    /// <summary>Gets the ID of another publisher that shares the related or corroborating URL.</summary>
    public string? RelatedContentPublisherId { get; init; }

    /// <summary>Gets the installed reader key for a reader or provider channel.</summary>
    public string? AdapterKey { get; init; }

    /// <summary>Gets the channel's setup selection policy.</summary>
    public string? Setup { get; init; }

    /// <summary>Gets the key of the plan target that collects the channel, or none for an unplanned source.</summary>
    public string? TargetKey { get; init; }

    /// <summary>Gets the alternate collection URL for the same channel.</summary>
    public string? Seed { get; init; }

    internal string PipelineUrl => Seed ?? Url;
}
