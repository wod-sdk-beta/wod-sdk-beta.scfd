using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Realtime.SignalR;
using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;

/// <summary>Registers and maps the SCFD hub, which only the host that serves the console needs.</summary>
public static class ScfdHubServiceExtensions
{
    /// <summary>Holds the path the hub is mapped at.</summary>
    public const string HubPath = "/hubs/scfd";

    /// <summary>Holds the configuration section of the run feed's defaults.</summary>
    public const string RunFeedSection = "Scfd:RunFeed";

    /// <summary>Registers SignalR, the run change feed and the broadcaster that sends the feed to the hub.</summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdRunHub(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.AddConventionalSignalR();
        services.AddScfdRunChangeFeed().BindConfiguration(RunFeedSection).ValidateOnStart();
        services.AddHostedService<RunChangeBroadcaster>();
        return services;
    }

    /// <summary>Maps <see cref="ScfdHub"/> at <see cref="HubPath"/> behind the access every API caller passes.</summary>
    /// <remarks>Send the key in the <c>X-Api-Key</c> header; a key in the URL query is not read.</remarks>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>The hub's endpoint convention builder.</returns>
    public static HubEndpointConventionBuilder MapScfdRunHub(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        return endpoints.MapHub<ScfdHub>(HubPath).RequireAuthorization(AccessPolicies.AnyCaller);
    }
}
