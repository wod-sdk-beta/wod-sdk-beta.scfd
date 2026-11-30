using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Entities;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Entities;

/// <summary>Registers the entity reads and change feed under the configured SCFD service endpoint.</summary>
public static class ScfdEntityClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IEntitiesBroker"/> using the settings and credential configured by
    /// <c>AddScfdClient</c>, which runs first. The caller needs <c>posts:read</c>.</summary>
    /// <param name="services">The consuming host's service collection.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdEntityClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<IEntitiesBroker, ApiEntitiesBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
