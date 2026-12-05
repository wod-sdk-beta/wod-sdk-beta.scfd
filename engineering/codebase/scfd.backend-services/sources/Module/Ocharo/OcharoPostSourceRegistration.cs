namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Ocharo;

/// <summary>The durable identifiers needed to run and pull one Ocharo source pipeline.</summary>
/// <param name="PostSourceKey">The named adapter.</param>
/// <param name="Seed">The reviewed listing URL.</param>
/// <param name="PostSourceId">The registered source.</param>
/// <param name="PipelineId">The standing pipeline.</param>
/// <param name="SubscriptionId">The filtered, resumable pull subscription.</param>
public sealed record OcharoPostSourceRegistration(string PostSourceKey, string Seed, Guid PostSourceId, Guid PipelineId, Guid SubscriptionId)
{
    /// <summary>The publisher, distinct from the reader or physical host.</summary>
    public required string PostPublisherId { get; init; }

    /// <summary>The channel within the publisher.</summary>
    public required string ChannelId { get; init; }

    /// <summary>The recurring event family if the channel represents a single family.</summary>
    public string? EventFamily { get; init; }
}
