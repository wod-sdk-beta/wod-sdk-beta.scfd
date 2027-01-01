using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Names the Ocharo publishers and channel types this instance registers.</summary>
/// <remarks>To register a source again, add its broker to the Ocharo composition and its ID and type here.</remarks>
/// <param name="ContentPublisherIds">The registry's publisher IDs whose channels are registered.</param>
/// <param name="ChannelTypes">The types of channel that are registered, for every registered publisher.</param>
public sealed record OcharoRegisteredSources(IReadOnlySet<string> ContentPublisherIds, IReadOnlySet<PlatformInstanceType> ChannelTypes)
{
    /// <summary>Gets the registered set: Afisha's website, <c>afisha</c>.</summary>
    public static OcharoRegisteredSources Current { get; } = new(
        new HashSet<string>(StringComparer.Ordinal) { "afisha" },
        new HashSet<PlatformInstanceType> { PlatformInstanceType.Other });

    /// <summary>Returns whether a registry route is registered: its publisher and channel type both are.</summary>
    /// <param name="route">The registry route.</param>
    internal bool Includes(OcharoContentSourceRegistry.CollectionRoute route)
    {
        return ContentPublisherIds.Contains(route.ContentPublisher.Id) && ChannelTypes.Contains(route.Profile.PlatformInstanceType);
    }
}
