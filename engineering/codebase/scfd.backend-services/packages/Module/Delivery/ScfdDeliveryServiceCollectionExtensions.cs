using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Registers the module's subscription and pull delivery store.</summary>
public static class ScfdDeliveryServiceCollectionExtensions
{
    /// <summary>Adds pull subscriptions to an existing SCFD module.</summary>
    public static IServiceCollection AddScfdDelivery(this IServiceCollection services)
    {
        services.AddUtcClock();
        services.TryAddScoped<IDeliveryBroker, ModuleDeliveryBroker>();
        services.TryAddScoped<ModuleDeliveryBroker>();
        return services;
    }
}
