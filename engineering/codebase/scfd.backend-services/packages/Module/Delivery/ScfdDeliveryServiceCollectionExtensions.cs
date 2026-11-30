using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Registers the module's subscription and pull delivery store.</summary>
public static class ScfdDeliveryServiceCollectionExtensions
{
    /// <summary>Adds pull subscriptions to an existing SCFD module.</summary>
    public static IServiceCollection AddScfdDelivery(this IServiceCollection services)
    {
        services.TryAddScoped<IDeliveryBroker, ModuleDeliveryBroker>();
        return services;
    }
}
