namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents the registered source, pipeline and subscription for one Ocharo channel.</summary>
/// <param name="PostSourceKey">The named adapter.</param>
/// <param name="Seed">The reviewed listing URL.</param>
/// <param name="PostSourceId">The registered source.</param>
/// <param name="PipelineId">The standing pipeline.</param>
/// <param name="SubscriptionId">The filtered, resumable pull subscription.</param>
public sealed record OcharoPostSourceRegistration(string PostSourceKey, string Seed, Guid PostSourceId, Guid PipelineId, Guid SubscriptionId)
{
    /// <summary>Gets the publisher's registry ID.</summary>
    public required string PostPublisherId { get; init; }

    /// <summary>Gets the channel's registry ID.</summary>
    public required string ChannelId { get; init; }

    /// <summary>Gets the recurring event family when the channel represents a single family.</summary>
    public string? EventFamily { get; init; }
}
