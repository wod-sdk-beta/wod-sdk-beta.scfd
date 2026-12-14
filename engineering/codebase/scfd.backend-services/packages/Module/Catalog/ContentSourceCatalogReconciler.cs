using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Keeps existing sources on when the catalog arrives: stamps their keys and records the entries.</summary>
/// <remarks>It never changes an existing record, and a rerun changes nothing.</remarks>
internal sealed class ContentSourceCatalogReconciler(IEnumerable<IContentSourceCatalog> catalogs, PostgresContentSourceCatalogRepository repository)
{
    internal async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        var offered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var catalog in catalogs)
        {
            offered.UnionWith(catalog.Entries().Select(entry => entry.Key));
            var links = await catalog.FindContentSourcesAsync(cancellationToken);
            foreach (var entry in links.GroupBy(link => link.EntryKey, StringComparer.Ordinal))
                await repository.StampAsync(entry.Key, [.. entry.Select(link => link.ContentSourceId).Distinct()], cancellationToken);
        }
        await repository.RecordUnregisteredAsync(offered, cancellationToken);
        await repository.RecordExistingAsync(cancellationToken);
    }
}

/// <summary>Reconciles the source catalog after the SCFD schema is ready, before the workers start.</summary>
public static class ContentSourceCatalogStartupExtensions
{
    /// <summary>Stamps each catalog's existing sources with their entry key and writes the missing records.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="ct">The token that cancels the reconcile.</param>
    public static async Task ReconcileScfdContentSourceCatalogAsync(this IServiceProvider services, CancellationToken ct)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ContentSourceCatalogReconciler>().ReconcileAsync(ct);
    }
}
