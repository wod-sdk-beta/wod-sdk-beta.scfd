using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace ScfdAdapters.Tests.Unit;

/// <summary>The registered sets with nothing left out, for the tests that exercise setup of a source the instance does not register
/// today: its reader, pipeline and registry rules stay covered while the instance registers Afisha's and OLX's websites only.</summary>
internal static class EverySource
{
    /// <summary>Gets every Ocharo publisher and every channel type.</summary>
    internal static OcharoRegisteredSources Ocharo { get; } = new(
        OcharoPostSourceRegistry.Current.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal),
        Enum.GetValues<PostSourceType>().ToHashSet());

    /// <summary>Gets every marketplace site the reviewed profiles declare.</summary>
    internal static MarketplaceRegisteredSites Marketplace { get; } = new(
        MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Site.Key).ToHashSet(StringComparer.Ordinal));
}
