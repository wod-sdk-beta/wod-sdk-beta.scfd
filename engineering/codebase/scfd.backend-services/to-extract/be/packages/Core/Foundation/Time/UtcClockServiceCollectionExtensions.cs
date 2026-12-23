using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace WoD.Sdk.Beta.Be.Foundation.Time;

/// <summary>Registers the UTC clock.</summary>
public static class UtcClockServiceCollectionExtensions
{
    /// <summary>Registers the UTC clock once, over the registered <see cref="TimeProvider"/> or the system one.</summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddUtcClock(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IUtcClock>(static provider =>
            new UtcClock(provider.GetService<TimeProvider>() ?? TimeProvider.System));

        return services;
    }
}
