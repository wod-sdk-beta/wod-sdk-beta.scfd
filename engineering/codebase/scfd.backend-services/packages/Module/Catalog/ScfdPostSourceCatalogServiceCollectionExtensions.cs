using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Registers the module's source catalog.</summary>
public static class ScfdPostSourceCatalogServiceCollectionExtensions
{
    /// <summary>Adds the instance's catalog record (<see cref="IPostSourceCatalogRecords"/>), its broker and the boot reconcile to an existing
    /// SCFD module; the catalogs themselves (<see cref="IPostSourceCatalog"/>) come from the host, and with none registered the list is
    /// empty. <c>AddScfdPostSources</c> calls it.</summary>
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
