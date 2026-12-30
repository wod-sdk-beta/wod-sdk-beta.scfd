using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Keeps existing sources on when the catalog arrives: stamps their keys and records the entries.</summary>
/// <remarks>It touches only accepted sources, never changes an existing record, and a rerun changes nothing.</remarks>
internal sealed class ContentSourceCatalogReconciler(IEnumerable<IContentSourceCatalog> catalogs, PostgresContentSourceCatalogRepository repository)
{
    /// <summary>Stamps and records the catalog entries of the sources this host's sync accepted.</summary>
    /// <param name="acceptedContentSourceIds">The ids of the sources the sync accepted.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    internal async Task ReconcileAsync(IReadOnlyList<Guid> acceptedContentSourceIds, CancellationToken cancellationToken)
    {
        var accepted = acceptedContentSourceIds.ToHashSet();
        var offered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var catalog in catalogs)
        {
            offered.UnionWith(catalog.Entries().Select(entry => entry.Key));
            var links = await catalog.FindContentSourcesAsync(cancellationToken);
            foreach (var entry in links.GroupBy(link => link.EntryKey, StringComparer.Ordinal))
                await repository.StampRangeAsync(entry.Key, [.. entry.Select(link => link.ContentSourceId).Where(accepted.Contains).Distinct()], cancellationToken);
        }
        await repository.RecordUnregisteredAsync(offered, accepted, cancellationToken);
        await repository.RecordExistingAsync(accepted, cancellationToken);
    }
}

/// <summary>Reconciles the source catalog after the SCFD schema is ready, before the workers start.</summary>
public static class ContentSourceCatalogStartupExtensions
{
    /// <summary>Stamps each catalog's accepted sources with their entry key and writes their missing records.</summary>
    /// <remarks>Does nothing for an empty list; a source this host did not load keeps its stamp and records.</remarks>
    /// <param name="services">The built host's services.</param>
    /// <param name="acceptedContentSourceIds">The ids of the sources the sync accepted.</param>
    /// <param name="ct">The token that cancels the reconcile.</param>
    public static async Task ReconcileScfdContentSourceCatalogAsync(
        this IServiceProvider services,
        IReadOnlyList<Guid> acceptedContentSourceIds,
        CancellationToken ct)
    {
        if (acceptedContentSourceIds.Count == 0)
            return;

        await using AsyncServiceScope scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ContentSourceCatalogReconciler>().ReconcileAsync(acceptedContentSourceIds, ct);
    }
}
