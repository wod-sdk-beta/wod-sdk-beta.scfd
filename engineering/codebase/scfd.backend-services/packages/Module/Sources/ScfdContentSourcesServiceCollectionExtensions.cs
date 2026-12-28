using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Registers the module's source reads: the console's Sources area and the source directory.</summary>
public static class ScfdContentSourcesServiceCollectionExtensions
{
    /// <summary>Adds the overview and directory brokers and the source catalog to an SCFD module.</summary>
    public static IServiceCollection AddScfdContentSources(this IServiceCollection services)
    {
        services.AddUtcClock();
        services.TryAddScoped<IContentSourceOverviewBroker, ModuleContentSourceOverviewBroker>();
        services.TryAddScoped<IContentSourceDirectoryBroker, ModuleContentSourceDirectoryBroker>();
        services.AddScfdContentSourceCatalog();
        return services;
    }
}
