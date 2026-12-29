using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Answers a subscription's rules from the post filters this host registers.</summary>
internal sealed class ModuleDeliveryCapabilities(IServiceScopeFactory scopes) : IDeliveryCapabilities
{
    /// <inheritdoc />
    public bool HasFilter(string filterKey)
    {
        // This object lives as long as the host, and a host may register a filter per scope.
        using var scope = scopes.CreateScope();
        return scope.ServiceProvider.GetServices<IDeliveryPostFilter>().Any(filter => filter.Key == filterKey)
            || DeliveryTagFilter.IsValid(filterKey);
    }
}
