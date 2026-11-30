using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Registers the module's capture and post store.</summary>
public static class ScfdPostsServiceCollectionExtensions
{
    /// <summary>Adds post resolution and reversible merge operations to an existing SCFD module.</summary>
    public static IServiceCollection AddScfdPosts(this IServiceCollection services)
    {
        services.TryAddScoped<IPostBroker, ModulePostBroker>();
        services.TryAddScoped<ModulePostBroker>();
        services.TryAddSingleton<PostTagsGate>();
        services.TryAddScoped<PostExtractionGate>();
        services.TryAddScoped<PostSections>();
        services.TryAddScoped<ImpliedTagResolver>();
        services.TryAddScoped<IPostProcessingBroker, ModulePostProcessingBroker>();
        return services;
    }
}
