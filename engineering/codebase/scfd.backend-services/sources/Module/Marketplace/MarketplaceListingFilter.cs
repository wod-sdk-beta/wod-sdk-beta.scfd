using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Delivers marketplace listings only; a search page, an article or an unrecognised post stays out.</summary>
/// <remarks>A revision that only adds or changes tags raises no <c>post.changed</c> here.</remarks>
public sealed class MarketplaceListingFilter : IDeliveryPostFilter
{
    /// <summary>The stable subscription filter key.</summary>
    public const string FilterKey = "marketplace-listing-v1";

    /// <inheritdoc />
    public string Key => FilterKey;

    /// <inheritdoc />
    public bool IsMatch(PostEnvelope envelope) => envelope.Type == PostType.Listing;

    /// <inheritdoc />
    public bool ShouldIgnoreTagOnlyUpdate => true;
}
