using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Runs;

/// <summary>Registers execution control explicitly under the configured SCFD service endpoint.</summary>
public static class ScfdRunClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IRunBroker"/> using the settings and credential configured by <c>AddScfdClient</c>, which runs first.</summary>
    /// <param name="services">The consuming host's service collection.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdRunClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<IRunBroker, ApiRunBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
