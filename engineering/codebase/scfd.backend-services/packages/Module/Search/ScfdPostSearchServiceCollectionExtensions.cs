using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Budget;
using WoW.Two.Sdk.Beta.Be.Scfd.Reads;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

/// <summary>Composes post retrieval on the SCFD store with optional embeddings and answer generation.</summary>
public static class ScfdPostSearchServiceCollectionExtensions
{
    /// <summary>Registers search without starting any indexing or making provider requests.</summary>
    public static OptionsBuilder<PostSearchOptions> AddScfdPostSearch(this IServiceCollection services)
    {
        services.TryAddScoped<PostSearchStore>();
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
