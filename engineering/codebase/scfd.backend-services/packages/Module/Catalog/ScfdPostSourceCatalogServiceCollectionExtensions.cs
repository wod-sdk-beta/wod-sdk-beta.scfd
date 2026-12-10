using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Registers the module's source catalog.</summary>
public static class ScfdPostSourceCatalogServiceCollectionExtensions
{
    /// <summary>Adds the catalog records, the broker and the boot reconcile; the catalogs come from the host.</summary>
    /// <param name="services">The service collection.</param>
    public static IServiceCollection AddScfdPostSourceCatalog(this IServiceCollection services)
    {
        services.TryAddScoped<PostgresPostSourceCatalogRepository>();
        services.TryAddScoped<IPostSourceCatalogRecords>(provider => provider.GetRequiredService<PostgresPostSourceCatalogRepository>());
        services.TryAddScoped<PostSourceCatalogBroker>();
        services.TryAddScoped<PostSourceCatalogReconciler>();
        return services;
    }
}
