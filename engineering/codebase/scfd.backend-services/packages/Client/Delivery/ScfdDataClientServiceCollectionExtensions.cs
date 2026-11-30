using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;

/// <summary>Registers the post, delivery and selector preview HTTP forms under the SCFD client's configured endpoint.</summary>
public static class ScfdDataClientServiceCollectionExtensions
{
    /// <summary>Adds post, delivery and selector preview brokers using the settings and credential registered by <c>AddScfdClient</c>,
    /// which runs first.</summary>
    public static IServiceCollection AddScfdDataClient(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddHttpClient<IPostBroker, ApiPostBroker>(ScfdHttp.Configure).WithCredentials();
        services.AddHttpClient<IPostProcessingBroker, ApiPostProcessingBroker>(ScfdHttp.Configure).WithCredentials();
        services.AddHttpClient<IDeliveryBroker, ApiDeliveryBroker>(ScfdHttp.Configure).WithCredentials();
        services.AddHttpClient<ISubscriptionPreviewBroker, ApiSubscriptionPreviewBroker>(ScfdHttp.Configure).WithCredentials();
        return services;
    }
}
