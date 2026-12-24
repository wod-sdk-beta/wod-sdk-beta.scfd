using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Registers the run change feed, which only a host that pushes run changes needs.</summary>
public static class RunChangeFeedServiceCollectionExtensions
{
    /// <summary>Registers <see cref="IRunChangeFeed"/> and its listener.</summary>
    /// <remarks>Call after <c>AddScfd</c>, which registers the data source.</remarks>
    /// <param name="services">The service collection to register into.</param>
    /// <returns>The options builder of the feed's defaults.</returns>
    public static OptionsBuilder<ScfdRunChangeFeedOptions> AddScfdRunChangeFeed(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        if (!services.Any(descriptor => descriptor.ServiceType == typeof(IRunChangeFeed)))
        {
            services.TryAddSingleton<PostgresRunChangeFeed>();
            services.TryAddSingleton<IRunChangeFeed>(provider => provider.GetRequiredService<PostgresRunChangeFeed>());
            services.AddHostedService(provider => provider.GetRequiredService<PostgresRunChangeFeed>());
        }

        return services.AddOptions<ScfdRunChangeFeedOptions>()
            .Validate(options => options.ReconnectDelay > TimeSpan.Zero && options.PingInterval > TimeSpan.Zero,
                "The reconnect delay and the ping interval must be positive.")
            .Validate(options => options.SubscriberCapacity >= 1, "A subscriber must buffer at least one change.");
    }
}
