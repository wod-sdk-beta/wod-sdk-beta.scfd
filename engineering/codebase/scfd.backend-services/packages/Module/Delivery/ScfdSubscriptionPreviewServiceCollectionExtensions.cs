using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Registers the module's selector preview.</summary>
public static class ScfdSubscriptionPreviewServiceCollectionExtensions
{
    /// <summary>Adds <see cref="ISubscriptionPreviewBroker"/> to an existing SCFD module: it counts what a selector would
    /// deliver over a container's live posts and writes nothing.</summary>
    public static IServiceCollection AddScfdSubscriptionPreview(this IServiceCollection services)
    {
        services.TryAddScoped<ISubscriptionPreviewBroker, ModuleSubscriptionPreviewBroker>();
        return services;
    }
}
