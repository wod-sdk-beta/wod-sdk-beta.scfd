using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Registers the module's selector preview.</summary>
public static class ScfdSubscriptionPreviewServiceCollectionExtensions
{
    /// <summary>Adds <see cref="ISubscriptionPreviewBroker"/> to an existing SCFD module.</summary>
    public static IServiceCollection AddScfdSubscriptionPreview(this IServiceCollection services)
    {
        services.AddUtcClock();
        services.TryAddScoped<PostExtractionGate>();
        services.TryAddScoped<ISubscriptionPreviewBroker, ModuleSubscriptionPreviewBroker>();
        return services;
    }
}
