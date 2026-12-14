using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Services;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Services;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Services;

namespace WoD.Sdk.Beta.Be.Eca;

/// <summary>Registers the ECA content package sync.</summary>
public static class EcaRegistrationServiceCollectionExtensions
{
    /// <summary>Registers the three vector syncs and their coordinator against their contracts.</summary>
    /// <remarks>The consumer supplies the ECA repositories, a data session and the Files brokers.</remarks>
    /// <param name="services">The services to add to.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddEcaRegistration(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<IContentPublisherSyncService, ContentPublisherSyncService>();
        services.TryAddScoped<IContentSourceSyncService, ContentSourceSyncService>();
        services.TryAddScoped<IContentSourceCategorySyncService, ContentSourceCategorySyncService>();
        services.TryAddScoped<IContentPackageSyncService, ContentPackageSyncService>();
        return services;
    }
}
