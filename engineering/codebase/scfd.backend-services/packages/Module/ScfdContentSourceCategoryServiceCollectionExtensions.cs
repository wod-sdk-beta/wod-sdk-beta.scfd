using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module;

/// <summary>Composes a content source's category entity into the module's store.</summary>
public static class ScfdContentSourceCategoryServiceCollectionExtensions
{
    /// <summary>Maps a source's category entity onto <c>scfd.content_source_categories</c>.</summary>
    /// <remarks>Register it before the first store read; registering the source again changes nothing.</remarks>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="source">The key of the source, which tells the source's rows from the others in the table.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdContentSourceCategories<TExternal>(this IServiceCollection services, ContentSourceKey source)
        where TExternal : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(services);

        if (services.Any(descriptor => descriptor.ServiceType == typeof(IScfdModelContribution) && descriptor.ImplementationInstance is IScfdModelContribution known && known.Key == source.Value))
            return services;

        services.AddSingleton<IScfdModelContribution>(new ContentSourceCategoryContribution<TExternal>(source));

        return services;
    }
}
