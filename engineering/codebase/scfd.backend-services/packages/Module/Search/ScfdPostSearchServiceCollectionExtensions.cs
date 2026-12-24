using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Reads;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

/// <summary>Composes post retrieval on the SCFD store with optional answer generation.</summary>
public static class ScfdPostSearchServiceCollectionExtensions
{
    /// <summary>Registers search without making provider requests.</summary>
    public static OptionsBuilder<PostSearchOptions> AddScfdPostSearch(this IServiceCollection services)
    {
        services.AddUtcClock();
        services.TryAddScoped<PostgresPostSearchRepository>();
        services.TryAddScoped<PostSearchAi>();
        services.TryAddScoped<IPostSearchService, PostSearchService>();
        services.AddScfdProcessingBudget();
        return services.AddOptions<PostSearchOptions>();
    }

    /// <summary>Registers the source directory and post broker for an in-process SCFD consumer.</summary>
    public static IServiceCollection AddScfdReads(this IServiceCollection services)
    {
        services.AddScfdPostSearch();
        services.TryAddScoped<IScfdReadBroker, ModuleScfdReadBroker>();
        return services;
    }
}
