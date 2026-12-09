namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Names the marketplace sites this instance registers: the sites whose readers the host composes. The catalog offers, and
/// setup provisions, only the searches of these sites; <see cref="MarketplaceProfiles"/> keeps declaring every site, so its data
/// checks still cover them all.</summary>
/// <remarks>Today the instance registers OLX's website only (Haven's listings), until it and Afisha's website run cleanly for a week
/// (decision of 2026-12-09). To register a site again, add its broker in
/// <see cref="MarketplaceServiceCollectionExtensions.AddScfdListingPostSources"/> and its site key here; no data file or migration
/// changes.</remarks>
/// <param name="SiteKeys">The registered sites' keys (<see cref="MarketplaceSite.Key"/>).</param>
public sealed record MarketplaceRegisteredSites(IReadOnlySet<string> SiteKeys)
{
    /// <summary>Gets the registered set: OLX (<see cref="MarketplaceSite.Olx"/>).</summary>
    public static MarketplaceRegisteredSites Current { get; } = new(new HashSet<string>(StringComparer.Ordinal) { MarketplaceSite.Olx.Key });

    /// <summary>Returns whether a site is registered.</summary>
    /// <param name="site">The marketplace site.</param>
    internal bool Includes(MarketplaceSite site) => SiteKeys.Contains(site.Key);
}
