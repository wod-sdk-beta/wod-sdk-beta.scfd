using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Subjects;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Subjects;

/// <summary>Registers the subject reads and change feed under the configured SCFD service endpoint.</summary>
public static class ScfdSubjectClientServiceCollectionExtensions
{
    /// <summary>Registers <see cref="ISubjectsBroker"/> under <c>AddScfdClient</c>'s settings.</summary>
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
