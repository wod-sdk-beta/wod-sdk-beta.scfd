using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Registers the module's source catalog.</summary>
public static class ScfdSourceCatalogServiceCollectionExtensions
{
    /// <summary>Adds the instance's catalog record (<see cref="ISourceCatalogRecords"/>), its broker and the boot reconcile to an existing
    /// SCFD module; the catalogs themselves (<see cref="ISourceCatalog"/>) come from the host, and with none registered the list is
    /// empty. <c>AddScfdSources</c> calls it.</summary>
    /// <param name="services">The service collection.</param>
    public static IServiceCollection AddScfdSourceCatalog(this IServiceCollection services)
    {
        services.TryAddScoped<SourceCatalogStore>();
        services.TryAddScoped<ISourceCatalogRecords>(provider => provider.GetRequiredService<SourceCatalogStore>());
        services.TryAddScoped<SourceCatalogBroker>();
        services.TryAddScoped<SourceCatalogReconciler>();
        return services;
    }
}
