using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Sources;

/// <summary>Registers the console's Sources reads under the configured SCFD service endpoint.</summary>
public static class ScfdPostSourceClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IPostSourceOverviewBroker"/>; <c>AddScfdClient</c> runs first.</summary>
    /// <param name="services">The consuming host's service collection.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdPostSourceClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<IPostSourceOverviewBroker, ApiPostSourceOverviewBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
