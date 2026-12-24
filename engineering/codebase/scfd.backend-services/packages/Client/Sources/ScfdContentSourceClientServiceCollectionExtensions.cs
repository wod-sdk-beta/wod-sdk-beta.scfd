using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Sources;

/// <summary>Registers the console's Sources reads under the configured SCFD service endpoint.</summary>
public static class ScfdContentSourceClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IContentSourceOverviewBroker"/> under <c>AddScfdClient</c>'s settings.</summary>
    /// <param name="services">The consuming host's service collection.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdContentSourceClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<IContentSourceOverviewBroker, ApiContentSourceOverviewBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
