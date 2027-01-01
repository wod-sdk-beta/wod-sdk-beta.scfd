using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Offers each registered marketplace site as a catalog entry keyed <c>marketplace.{siteKey}</c>.</summary>
/// <remarks>Described in <c>engineering/development/source-catalog.md</c>.</remarks>
/// <param name="registry">The registry the entry's sources are found in.</param>
/// <param name="provisioner">The setup a turned-on <c>new</c> entry runs.</param>
public sealed class MarketplaceContentSourceCatalog(IRegistrationBroker registry, MarketplaceProvisioner provisioner) : IContentSourceCatalog
{
    /// <summary>Holds the catalog's key.</summary>
    public const string CatalogKey = "marketplace";

    private const string Prefix = CatalogKey + ".";

    private static readonly MarketplaceRegisteredSites Registered = MarketplaceRegisteredSites.Current;

    private static readonly IReadOnlyList<CatalogEntry> All = Build();

    /// <summary>Returns the catalog key of a site.</summary>
    /// <param name="siteKey">The site's key.</param>
    public static string EntryKey(string siteKey)
    {
        return Prefix + siteKey;
    }

    /// <inheritdoc />
    public string Key => CatalogKey;

    /// <inheritdoc />
    public IReadOnlyList<CatalogEntry> Entries()
    {
        return All;
    }

    /// <inheritdoc />
    public async Task<Result<CatalogSetUp>> SetUpAsync(string entryKey, CancellationToken cancellationToken = default)
    {
        if (All.SingleOrDefault(entry => entry.Key == entryKey) is null)
            return Result<CatalogSetUp>.Fail(MarketplaceErrorTexts.CatalogEntryNotFound.ToError(AppErrorType.NotFound, [("key", entryKey)]));

        string siteKey = entryKey[Prefix.Length..];
        var contentSourceIds = new List<Guid>();
        foreach (MarketplaceProfile profile in MarketplaceProfiles.All.Where(profile => profile.Searches.Any(search => search.Site.Key == siteKey && Registered.Includes(search.Site))))
        {
            var setup = await provisioner.EnsureAsync(profile, enableSchedules: false, MarketplaceKeyActionType.None,
                cancellationToken, siteKey: siteKey, recordCatalog: false);

            if (setup is not Result<MarketplaceSetup>.Success { Value: var value })
                return Result<CatalogSetUp>.Fail(((Result<MarketplaceSetup>.Failure)setup).Error);

            contentSourceIds.AddRange(value.Searches.Select(search => search.ContentSourceId));
        }

        return Result<CatalogSetUp>.Ok(new CatalogSetUp([.. contentSourceIds.Distinct()]));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogContentSourceLink>> FindContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        var links = new List<CatalogContentSourceLink>();
        foreach (MarketplaceProfile profile in MarketplaceProfiles.All)
        {
            if (await registry.GetAllTenantsAsync(cancellationToken) is not Result<IReadOnlyList<TenantModel>>.Success { Value: var tenants }
                || tenants.SingleOrDefault(item => item.Slug == profile.TenantSlug) is not { } tenant
                || await registry.GetAllContentSourcesAsync(cancellationToken) is not Result<IReadOnlyList<ContentSourceModel>>.Success { Value: var sources })
                continue;

            foreach (MarketplaceSite site in profile.Searches.Select(search => search.Site).Where(Registered.Includes).Distinct())
                if (MarketplaceProvisioner.FindContentSource(sources, site) is { } source)
                    links.Add(new CatalogContentSourceLink(EntryKey(site.Key), source.Id));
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

        return new CatalogHost(spec.PlatformInstanceType, spec.Url);
    }
}
