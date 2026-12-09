using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Names the Ocharo sources this instance registers: the publishers and the channel types of them whose readers the host
/// composes. The catalog offers, and setup provisions, only these routes; <see cref="OcharoPostSourceRegistry"/> keeps declaring
/// every publisher, so its data checks still cover them all.</summary>
/// <remarks>Today the instance registers Afisha's website only, until it and OLX's website run cleanly for a week (decision of
/// 2026-12-09). To register a source again, add its broker in <see cref="OcharoServiceCollectionExtensions.AddOcharoEventPostSources"/>
/// and its publisher ID and channel type here; no data file or migration changes.</remarks>
/// <param name="PostPublisherIds">The registry's publisher IDs whose channels are registered.</param>
/// <param name="ChannelTypes">The types of channel that are registered, for every registered publisher.</param>
public sealed record OcharoRegisteredSources(IReadOnlySet<string> PostPublisherIds, IReadOnlySet<PostSourceType> ChannelTypes)
{
    /// <summary>Gets the registered set: Afisha's website (<c>afisha</c>, <see cref="PostSourceType.Web"/>).</summary>
    public static OcharoRegisteredSources Current { get; } = new(
        new HashSet<string>(StringComparer.Ordinal) { "afisha" },
        new HashSet<PostSourceType> { PostSourceType.Web });

    /// <summary>Returns whether a registry route is registered: its publisher and its channel's type both are.</summary>
    /// <param name="route">The registry route.</param>
    internal bool Includes(OcharoPostSourceRegistry.CollectionRoute route) =>
        PostPublisherIds.Contains(route.PostPublisher.Id) && ChannelTypes.Contains(route.Profile.Type);
}
