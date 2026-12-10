using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Registers the module's selector preview.</summary>
public static class ScfdSubscriptionPreviewServiceCollectionExtensions
{
    /// <summary>Adds <see cref="ISubscriptionPreviewBroker"/> to an existing SCFD module.</summary>
    public static IServiceCollection AddScfdSubscriptionPreview(this IServiceCollection services)
    {
        services.TryAddScoped<ISubscriptionPreviewBroker, ModuleSubscriptionPreviewBroker>();
        return services;
    }
}
