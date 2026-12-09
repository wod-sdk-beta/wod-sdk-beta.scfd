using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Offers the registered marketplace sites (<see cref="MarketplaceRegisteredSites.Current"/>) to the instance's source catalog:
/// one entry per distinct registered site across the reviewed profiles, keyed <c>marketplace.{siteKey}</c>.</summary>
/// <remarks>A site's searches turn on and off with its entry, whichever profile lists them; its sources land in each profile's private
/// container, one per site and intake mode, so a site with a collected and an import-only variant (BirBir) is one entry covering two
/// sources. Listing the entries performs no I/O.</remarks>
/// <param name="registry">The registry the entry's sources are found in.</param>
/// <param name="provisioner">The setup a turned-on <c>new</c> entry runs.</param>
public sealed class MarketplacePostSourceCatalog(IRegistrationBroker registry, MarketplaceProvisioner provisioner) : IPostSourceCatalog
{
    /// <summary>Holds the catalog's key.</summary>
    public const string CatalogKey = "marketplace";

    private const string Prefix = CatalogKey + ".";

    private static readonly MarketplaceRegisteredSites Registered = MarketplaceRegisteredSites.Current;

    private static readonly IReadOnlyList<CatalogEntry> All = Build();

    /// <summary>Returns the catalog key of a site.</summary>
    /// <param name="siteKey">The site's key.</param>
    public static string EntryKey(string siteKey) => Prefix + siteKey;

    /// <inheritdoc />
    public string Key => CatalogKey;

    /// <inheritdoc />
    public IReadOnlyList<CatalogEntry> Entries() => All;

    /// <inheritdoc />
    public async Task<Result<CatalogSetUp>> SetUpAsync(string entryKey, CancellationToken cancellationToken = default)
    {
        if (All.SingleOrDefault(entry => entry.Key == entryKey) is null)
            return Result<CatalogSetUp>.Fail(AppErrorFactory.NotFound($"No marketplace catalog entry has the key '{entryKey}'."));

        string siteKey = entryKey[Prefix.Length..];
        var postSourceIds = new List<Guid>();
        foreach (MarketplaceProfile profile in MarketplaceProfiles.All.Where(profile => profile.Searches.Any(search => search.Site.Key == siteKey && Registered.Includes(search.Site))))
        {
            var setup = await provisioner.EnsureAsync(profile, enableSchedules: false, MarketplaceKeyActionType.None, allowAi: false, modelProcessing: null,
                cancellationToken, siteKey: siteKey, recordCatalog: false);

            if (setup is not Result<MarketplaceSetup>.Success { Value: var value })
                return Result<CatalogSetUp>.Fail(((Result<MarketplaceSetup>.Failure)setup).Error);

            postSourceIds.AddRange(value.Searches.Select(search => search.PostSourceId));
        }

        return Result<CatalogSetUp>.Ok(new CatalogSetUp([.. postSourceIds.Distinct()]));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogPostSourceLink>> FindPostSourcesAsync(CancellationToken cancellationToken = default)
    {
        var links = new List<CatalogPostSourceLink>();
        foreach (MarketplaceProfile profile in MarketplaceProfiles.All)
        {
            if (await registry.ListTenantsAsync(cancellationToken) is not Result<IReadOnlyList<TenantModel>>.Success { Value: var tenants }
                || tenants.SingleOrDefault(item => item.Slug == profile.TenantSlug) is not { } tenant
                || await registry.ListPostSourcesAsync(cancellationToken) is not Result<IReadOnlyList<PostSourceModel>>.Success { Value: var sources })
                continue;

            foreach (MarketplaceSite site in profile.Searches.Select(search => search.Site).Where(Registered.Includes).Distinct())
                if (MarketplaceProvisioner.FindPostSource(sources, site) is { } source)
                    links.Add(new CatalogPostSourceLink(EntryKey(site.Key), source.Id));
        }

        return links;
    }

    private static IReadOnlyList<CatalogEntry> Build()
    {
        var searches = MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Where(search => Registered.Includes(search.Site)).ToArray();
        return [.. searches.GroupBy(search => search.Site.Key, StringComparer.Ordinal).Select(site => new CatalogEntry
        {
            Key = EntryKey(site.Key), Catalog = CatalogKey, Name = site.First().Site.Name, Type = CatalogType.Listings,
            Hosts = [.. site.Select(search => HostOf(search.Site)).Distinct()],
            Channels = site.Count(),
        })];
    }

    /// <summary>Names the host a site's source is read from: its type and address.</summary>
    private static CatalogHost HostOf(MarketplaceSite site)
    {
        var spec = MarketplaceProvisioner.SpecOf(site);

        return new CatalogHost(spec.Type, spec.Url);
    }
}
