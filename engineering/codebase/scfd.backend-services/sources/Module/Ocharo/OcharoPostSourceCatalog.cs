using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Offers the Ocharo registry's registered publishers (<see cref="OcharoRegisteredSources.Current"/>) to the instance's source
/// catalog: one entry per registered publisher with at least one registered channel in <c>reader</c> or <c>provider</c> mode, keyed
/// <c>ocharo.{postPublisherId}</c>.</summary>
/// <remarks>A publisher or channel that is not registered is no entry or channel, and a publisher with no collectible channel is no
/// entry, since nothing of it could run. An entry's sources land in the owning
/// tenant's <c>ocharo-events</c> container, as <c>ocharo setup</c> puts them, one per host (an Instagram channel's host is its username, a Telegram channel's its <c>tg:{username}</c>).
/// Listing the entries performs no I/O.</remarks>
/// <param name="registry">The registry the entry's sources are found in.</param>
/// <param name="provisioner">The setup a turned-on <c>new</c> entry runs.</param>
public sealed class OcharoPostSourceCatalog(IRegistrationBroker registry, OcharoPostSourceProvisioner provisioner) : IPostSourceCatalog
{
    /// <summary>Holds the catalog's key.</summary>
    public const string CatalogKey = "ocharo";

    private const string Prefix = CatalogKey + ".";

    private static readonly IReadOnlyList<CatalogEntry> All = Build();

    /// <summary>Returns the catalog key of a publisher.</summary>
    /// <param name="postPublisherId">The registry's publisher ID.</param>
    public static string EntryKey(string postPublisherId) => Prefix + postPublisherId;

    /// <inheritdoc />
    public string Key => CatalogKey;

    /// <inheritdoc />
    public IReadOnlyList<CatalogEntry> Entries() => All;

    /// <inheritdoc />
    public async Task<Result<CatalogSetUp>> SetUpAsync(string entryKey, CancellationToken cancellationToken = default)
    {
        if (All.SingleOrDefault(entry => entry.Key == entryKey) is null)
            return Result<CatalogSetUp>.Fail(AppErrorFactory.NotFound($"No Ocharo catalog entry has the key '{entryKey}'."));

        var setup = await provisioner.EnsureAsync(enableSchedules: false, cancellationToken, includeInstagram: true,
            postPublisherIds: [entryKey[Prefix.Length..]], modelProcessing: null, recordCatalog: false);

        return setup is Result<OcharoSetup>.Success { Value: var value }
            ? Result<CatalogSetUp>.Ok(new CatalogSetUp([.. value.PostSources.Select(source => source.PostSourceId).Distinct()]))
            : Result<CatalogSetUp>.Fail(((Result<OcharoSetup>.Failure)setup).Error);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogPostSourceLink>> FindPostSourcesAsync(CancellationToken cancellationToken = default)
    {
        if (await registry.ListTenantsAsync(cancellationToken) is not Result<IReadOnlyList<WoW.Two.Sdk.Beta.Be.Scfd.Tenants.TenantModel>>.Success { Value: var tenants }
            || tenants.SingleOrDefault(item => item.Slug == OcharoPostSourceProvisioner.DefaultTenantSlug) is not { } tenant
            || await registry.ListPostSourcesAsync(cancellationToken) is not Result<IReadOnlyList<PostSourceModel>>.Success { Value: var sources })
            return [];

        var specs = OcharoPostSourceRegistry.Current
            .RegisteredRoutes(includeInstagram: true, OcharoPostSourceRegistry.Current.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
            .Select(route => (Entry: EntryKey(route.PostPublisher.Id), Spec: OcharoPostSourceProvisioner.SpecOf(route)))
            .Where(row => row.Spec is not null)
            .ToArray();
        var links = new List<CatalogPostSourceLink>();
        foreach (var entry in All)
            foreach (var spec in specs.Where(row => row.Entry == entry.Key).Select(row => row.Spec!))
                if (OcharoPostSourceProvisioner.FindPostSource([.. sources], spec) is { } source
                    && !links.Any(link => link.EntryKey == entry.Key && link.PostSourceId == source.Id))
                    links.Add(new CatalogPostSourceLink(entry.Key, source.Id));

        return links;
    }

    private static IReadOnlyList<CatalogEntry> Build()
    {
        OcharoPostSourceRegistry registry = OcharoPostSourceRegistry.Current;
        var routes = registry.RegisteredRoutes(includeInstagram: true, registry.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
            .ToLookup(route => route.PostPublisher.Id, StringComparer.Ordinal);
        var entries = new List<CatalogEntry>();
        foreach (OcharoPostPublisher publisher in registry.PostPublishers.OrderBy(publisher => publisher.Rank))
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
    private static CatalogHost HostOf(OcharoPostSourceRegistry.CollectionRoute route)
    {
        var spec = OcharoPostSourceProvisioner.SpecOf(route)
            ?? throw new InvalidOperationException($"The channel {route.PostPublisher.Id}/{route.Channel.Id} has no source address.");

        return new CatalogHost(spec.Type, spec.Url);
    }
}
