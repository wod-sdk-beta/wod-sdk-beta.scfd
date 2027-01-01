using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Offers each registered Ocharo publisher as a catalog entry keyed <c>ocharo.{contentPublisherId}</c>.</summary>
/// <remarks>Described in <c>engineering/development/source-catalog.md</c>.</remarks>
/// <param name="registry">The registry the entry's sources are found in.</param>
/// <param name="provisioner">The setup a turned-on <c>new</c> entry runs.</param>
public sealed class OcharoContentSourceCatalog(IRegistrationBroker registry, OcharoContentSourceProvisioner provisioner) : IContentSourceCatalog
{
    /// <summary>Holds the catalog's key.</summary>
    public const string CatalogKey = "ocharo";

    private const string Prefix = CatalogKey + ".";

    private static readonly IReadOnlyList<CatalogEntry> All = Build();

    /// <summary>Returns the catalog key of a publisher.</summary>
    /// <param name="contentPublisherId">The registry's publisher ID.</param>
    public static string EntryKey(string contentPublisherId)
    {
        return Prefix + contentPublisherId;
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
            return Result<CatalogSetUp>.Fail(OcharoErrorTexts.CatalogEntryNotFound.ToError(AppErrorType.NotFound, [("key", entryKey)]));

        var setup = await provisioner.EnsureAsync(enableSchedules: false, cancellationToken, includeInstagram: true,
            contentPublisherIds: [entryKey[Prefix.Length..]], recordCatalog: false);

        return setup is Result<OcharoSetup>.Success { Value: var value }
            ? Result<CatalogSetUp>.Ok(new CatalogSetUp([.. value.ContentSources.Select(source => source.ContentSourceId).Distinct()]))
            : Result<CatalogSetUp>.Fail(((Result<OcharoSetup>.Failure)setup).Error);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogContentSourceLink>> FindContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        if (await registry.GetAllTenantsAsync(cancellationToken) is not Result<IReadOnlyList<WoD.Sdk.Beta.Be.Scfd.Tenants.TenantModel>>.Success { Value: var tenants }
            || tenants.SingleOrDefault(item => item.Slug == OcharoContentSourceProvisioner.DefaultTenantSlug) is not { } tenant
            || await registry.GetAllContentSourcesAsync(cancellationToken) is not Result<IReadOnlyList<ContentSourceModel>>.Success { Value: var sources })
            return [];

        var specs = OcharoContentSourceRegistry.Current
            .RegisteredRoutes(includeInstagram: true, OcharoContentSourceRegistry.Current.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
            .Select(route => (Entry: EntryKey(route.ContentPublisher.Id), Spec: OcharoContentSourceProvisioner.SpecOf(route)))
            .Where(row => row.Spec is not null)
            .ToArray();
        var links = new List<CatalogContentSourceLink>();
        foreach (var entry in All)
            foreach (var spec in specs.Where(row => row.Entry == entry.Key).Select(row => row.Spec!))
                if (OcharoContentSourceProvisioner.FindContentSource([.. sources], spec) is { } source
                    && !links.Any(link => link.EntryKey == entry.Key && link.ContentSourceId == source.Id))
                    links.Add(new CatalogContentSourceLink(entry.Key, source.Id));

        return links;
    }

    private static IReadOnlyList<CatalogEntry> Build()
    {
        OcharoContentSourceRegistry registry = OcharoContentSourceRegistry.Current;
        var routes = registry.RegisteredRoutes(includeInstagram: true, registry.ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
            .ToLookup(route => route.ContentPublisher.Id, StringComparer.Ordinal);
        var entries = new List<CatalogEntry>();
        foreach (OcharoContentPublisher publisher in registry.ContentPublishers.OrderBy(publisher => publisher.Rank))
        {
            var collectible = routes[publisher.Id].ToArray();

            if (collectible.Length == 0)
                continue;

            entries.Add(new CatalogEntry
            {
                Key = EntryKey(publisher.Id), Catalog = CatalogKey, Name = publisher.Name, Description = publisher.Coverage, Type = CatalogType.Events,
                Hosts = [.. collectible.Select(HostOf).Distinct()],
                Channels = collectible.Length,
            });
        }

        return entries;
    }

    /// <summary>Names the host a channel's source is read from: its type and address.</summary>
    private static CatalogHost HostOf(OcharoContentSourceRegistry.CollectionRoute route)
    {
        var spec = OcharoContentSourceProvisioner.SpecOf(route)
            ?? throw new InvalidOperationException($"The channel {route.ContentPublisher.Id}/{route.Channel.Id} has no source address.");

        return new CatalogHost(spec.PlatformInstanceType, spec.Url);
    }
}
