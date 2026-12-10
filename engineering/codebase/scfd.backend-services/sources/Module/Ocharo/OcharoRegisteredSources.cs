using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Names the Ocharo publishers and channel types this instance registers.</summary>
/// <remarks>To register a source again, add its broker to the Ocharo composition and its ID and type here.</remarks>
/// <param name="PostPublisherIds">The registry's publisher IDs whose channels are registered.</param>
/// <param name="ChannelTypes">The types of channel that are registered, for every registered publisher.</param>
public sealed record OcharoRegisteredSources(IReadOnlySet<string> PostPublisherIds, IReadOnlySet<PostSourceType> ChannelTypes)
{
    /// <summary>Gets the registered set: Afisha's website (<c>afisha</c>, <see cref="PostSourceType.Web"/>).</summary>
    public static OcharoRegisteredSources Current { get; } = new(
        new HashSet<string>(StringComparer.Ordinal) { "afisha" },
        new HashSet<PostSourceType> { PostSourceType.Web });

    /// <summary>Returns whether a registry route is registered: its publisher and channel type both are.</summary>
    /// <param name="route">The registry route.</param>
    internal bool Includes(OcharoPostSourceRegistry.CollectionRoute route) =>
        PostPublisherIds.Contains(route.PostPublisher.Id) && ChannelTypes.Contains(route.Profile.Type);
}
