using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Reads;

/// <summary>Reads harvested listings through the separate real-estate API.</summary>
public interface IRealEstateSearchBroker
{
    /// <summary>Searches one listing category or reads a saved page through its original route.</summary>
    Task<Result<PostSearchResult>> SearchListings(RealEstateSearchFilter filter, PostSearchQuery query,
        CancellationToken cancellationToken = default);
}
