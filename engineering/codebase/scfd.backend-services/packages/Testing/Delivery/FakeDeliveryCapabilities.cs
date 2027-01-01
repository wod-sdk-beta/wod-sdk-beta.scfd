using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Answers a subscription's rules from the post filters a fake was given.</summary>
internal sealed class FakeDeliveryCapabilities(IReadOnlyDictionary<string, IDeliveryPostFilter> filters) : IDeliveryCapabilities
{
    /// <inheritdoc />
    public bool HasFilter(string filterKey)
    {
        return filters.ContainsKey(filterKey) || DeliveryTagFilter.IsValid(filterKey);
    }
}
