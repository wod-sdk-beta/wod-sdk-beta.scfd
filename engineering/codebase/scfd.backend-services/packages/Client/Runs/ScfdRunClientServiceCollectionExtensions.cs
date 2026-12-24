using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Runs;

/// <summary>Registers execution control explicitly under the configured SCFD service endpoint.</summary>
public static class ScfdRunClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IRunBroker"/> under <c>AddScfdClient</c>'s settings.</summary>
    /// <param name="services">The consuming host's service collection.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdRunClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<IRunBroker, ApiRunBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
