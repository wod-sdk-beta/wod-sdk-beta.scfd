using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

namespace Scfd.Api.Configurations;

internal static class SubscriptionSelectorConfiguration
{
    /// <summary>Composes the broker behind the <c>subscriptions</c> verb and selectors as extraction demand.</summary>
    internal static void AddSubscriptionSelectors(this WebApplicationBuilder builder)
    {
        builder.Services.AddScfdSubscriptionOperations();
        builder.Services.AddScfdSelectorDemand();
    }
}
