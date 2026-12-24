using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Registers the module's source catalog.</summary>
public static class ScfdContentSourceCatalogServiceCollectionExtensions
{
    /// <summary>Adds the catalog records, the broker and the boot reconcile; the catalogs come from the host.</summary>
    /// <param name="services">The service collection.</param>
    public static IServiceCollection AddScfdContentSourceCatalog(this IServiceCollection services)
    {
        services.AddUtcClock();
        services.TryAddScoped<PostgresContentSourceCatalogRepository>();
        services.TryAddScoped<IContentSourceCatalogRecords>(provider => provider.GetRequiredService<PostgresContentSourceCatalogRepository>());
        services.TryAddScoped<ContentSourceCatalogBroker>();
        services.TryAddScoped<ContentSourceCatalogReconciler>();
        return services;
    }
}
