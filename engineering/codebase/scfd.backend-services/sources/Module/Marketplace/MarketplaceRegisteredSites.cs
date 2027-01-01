namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Names the marketplace sites this instance registers.</summary>
/// <remarks>To register a site again, add its broker to the marketplace composition and its site key here.</remarks>
/// <param name="SiteKeys">The registered sites' keys (<see cref="MarketplaceSite.Key"/>).</param>
public sealed record MarketplaceRegisteredSites(IReadOnlySet<string> SiteKeys)
{
    /// <summary>Gets the registered set: OLX (<see cref="MarketplaceSite.Olx"/>).</summary>
    public static MarketplaceRegisteredSites Current { get; } = new(new HashSet<string>(StringComparer.Ordinal) { MarketplaceSite.Olx.Key });

    /// <summary>Returns whether a site is registered.</summary>
    /// <param name="site">The marketplace site.</param>
    internal bool Includes(MarketplaceSite site)
    {
        return SiteKeys.Contains(site.Key);
    }
}
