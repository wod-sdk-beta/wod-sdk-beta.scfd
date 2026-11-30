using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Sources;

/// <summary>Registers the console's Sources reads under the configured SCFD service endpoint.</summary>
public static class ScfdSourceClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ISourceOverviewBroker"/> using the settings and credential configured by
    /// <c>AddScfdClient</c>, which runs first.</summary>
    /// <param name="services">The consuming host's service collection.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdSourceClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<ISourceOverviewBroker, ApiSourceOverviewBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
