using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Offers the Ocharo registry's publishers to the instance's source catalog: one entry per publisher with at least one
/// channel in <c>reader</c> or <c>provider</c> mode, keyed <c>ocharo.{postPublisherId}</c>.</summary>
/// <remarks>A publisher with no collectible channel is no entry, since nothing of it could run. An entry's sources land in the owning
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

        var links = new List<CatalogPostSourceLink>();
        foreach (var entry in All)
            foreach (var host in entry.Hosts)
                foreach (var source in sources.Where(item => item.Family == host.Family && item.Handle == host.Handle))
                    links.Add(new CatalogPostSourceLink(entry.Key, source.Id));

        return links;
    }

    private static IReadOnlyList<CatalogEntry> Build()
    {
        OcharoPostSourceRegistry registry = OcharoPostSourceRegistry.Current;
        var routes = registry.Routes(includeInstagram: true, registry.PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal))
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

    /// <summary>Names the host a channel's source is stored under: the family its specification maps to, and its
    /// handle.</summary>
    private static CatalogHost HostOf(OcharoPostSourceRegistry.CollectionRoute route)
    {
        var handle = HandleOf(route.Profile.Family, route.Channel.PipelineUrl);
        var family = OcharoPostSourceProvisioner.FamilyOf(
            route.PostPublisher,
            route.Channel,
            route.Profile,
            handle);

        return new CatalogHost(family, handle);
    }

    /// <summary>Names the host a channel's source carries: the seed's host, an Instagram account's username, or a Telegram
    /// channel's <c>tg:{username}</c>.</summary>
    private static string HandleOf(PostSourceFamily family, string seed) =>
        OcharoPostSourceRegistry.TryReadHandle(family, seed, out string handle) ? handle : new Uri(seed).IdnHost;
}
