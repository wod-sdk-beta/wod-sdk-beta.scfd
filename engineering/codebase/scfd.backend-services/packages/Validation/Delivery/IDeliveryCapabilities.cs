namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Answers what a subscription's rules ask about the host that delivers it.</summary>
internal interface IDeliveryCapabilities
{
    /// <summary>Whether the host can apply a post filter: a registered key, or a tag filter.</summary>
    /// <param name="filterKey">The filter's key.</param>
    bool HasFilter(string filterKey);
}
