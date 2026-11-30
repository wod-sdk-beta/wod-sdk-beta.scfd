using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Registers the module's read side of the console's Sources area.</summary>
public static class ScfdSourcesServiceCollectionExtensions
{
    /// <summary>Adds <see cref="ISourceOverviewBroker"/> to an existing SCFD module; it reads the run, post and delivery
    /// tables whether or not this host registers their brokers. It also adds the source catalog's record and broker
    /// (<see cref="ScfdSourceCatalogServiceCollectionExtensions.AddScfdSourceCatalog"/>).</summary>
    public static IServiceCollection AddScfdSources(this IServiceCollection services)
    {
        services.TryAddScoped<ISourceOverviewBroker, ModuleSourceOverviewBroker>();
        services.AddScfdSourceCatalog();
        return services;
    }
}
