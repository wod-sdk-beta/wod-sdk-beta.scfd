using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Subjects;

/// <summary>Registers the subject reads and change feed under the configured SCFD service endpoint.</summary>
public static class ScfdSubjectClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ISubjectsBroker"/> using the settings and credential configured by
    /// <c>AddScfdClient</c>, which runs first. The caller needs <c>posts:read</c>.</summary>
    /// <param name="services">The consuming host's service collection.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdSubjectClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<ISubjectsBroker, ApiSubjectsBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
