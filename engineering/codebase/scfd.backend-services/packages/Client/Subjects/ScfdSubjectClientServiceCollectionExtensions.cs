using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Subjects;

/// <summary>Registers the subject reads and change feed under the configured SCFD service endpoint.</summary>
public static class ScfdSubjectClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ISubjectsBroker"/>; <c>AddScfdClient</c> runs first.</summary>
    /// <remarks>The caller needs <c>posts:read</c>.</remarks>
    /// <param name="services">The consuming host's service collection.</param>
    /// <returns>The same collection for chaining.</returns>
    public static IServiceCollection AddScfdSubjectClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<ISubjectsBroker, ApiSubjectsBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
