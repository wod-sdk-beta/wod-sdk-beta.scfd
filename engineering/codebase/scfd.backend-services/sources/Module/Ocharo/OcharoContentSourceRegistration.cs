namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents the registered source, pipeline and subscription for one Ocharo channel.</summary>
/// <param name="ContentSourceKey">The named adapter.</param>
/// <param name="Seed">The reviewed listing URL.</param>
/// <param name="ContentSourceId">The registered source.</param>
/// <param name="PipelineId">The standing pipeline.</param>
/// <param name="SubscriptionId">The filtered, resumable pull subscription.</param>
public sealed record OcharoContentSourceRegistration(string ContentSourceKey, string Seed, Guid ContentSourceId, Guid PipelineId, Guid SubscriptionId)
{
    /// <summary>Gets the publisher's registry ID.</summary>
    public required string ContentPublisherId { get; init; }

    /// <summary>Gets the channel's registry ID.</summary>
    public required string ChannelId { get; init; }

    /// <summary>Gets the recurring event family when the channel represents a single family.</summary>
    public string? EventFamily { get; init; }
}
