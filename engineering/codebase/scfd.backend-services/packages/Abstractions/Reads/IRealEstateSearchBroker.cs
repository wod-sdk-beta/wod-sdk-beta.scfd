using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Reads;

/// <summary>Reads collected listings through the separate real-estate API.</summary>
public interface IRealEstateSearchBroker
{
    /// <summary>Searches one listing category or reads a saved page through its original route.</summary>
    /// <remarks>Use the previous result's page size to continue its page boundaries.</remarks>
    Task<Result<PostSearchResult>> SearchListings(RealEstateSearchFilter filter, PostSearchQuery query,
        CancellationToken cancellationToken = default);
}
