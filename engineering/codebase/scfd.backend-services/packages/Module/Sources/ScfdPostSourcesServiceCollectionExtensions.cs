using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Registers the module's read side of the console's Sources area.</summary>
public static class ScfdPostSourcesServiceCollectionExtensions
{
    /// <summary>Adds <see cref="IPostSourceOverviewBroker"/> and the source catalog to an SCFD module.</summary>
    public static IServiceCollection AddScfdPostSources(this IServiceCollection services)
    {
        services.TryAddScoped<IPostSourceOverviewBroker, ModulePostSourceOverviewBroker>();
        services.AddScfdPostSourceCatalog();
        return services;
    }
}
