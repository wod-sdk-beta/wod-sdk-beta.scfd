using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Registers what a host needs to cut a consumer over to a selector subscription.</summary>
public static class ScfdSubscriptionSelectorsServiceCollectionExtensions
{
    /// <summary>Adds <see cref="ISubscriptionOperationsBroker"/> to an existing SCFD module.</summary>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdSubscriptionOperations(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.TryAddScoped<ISubscriptionOperationsBroker, SubscriptionOperationsBroker>();
        return services;
    }

    /// <summary>Adds the active selector subscriptions as a source of Layer 2 extraction demand.</summary>
    /// <remarks>Replaces <see cref="IPostExtractionDemand"/> in either call order; adds the extraction hook.</remarks>
    /// <param name="services">The service collection to configure.</param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddScfdSelectorDemand(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddUtcClock();
        services.AddOptions();
        services.Replace(ServiceDescriptor.Singleton<IPostExtractionDemand, SelectorPostExtractionDemand>());
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ISelectorUpdateHook, SelectorExtractionHook>());
        return services;
    }
}
