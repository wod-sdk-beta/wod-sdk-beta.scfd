using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Reads;

/// <summary>Reads collected listings through the separate real-estate API.</summary>
public interface IRealEstateSearchBroker
{
    /// <summary>Searches one listing category or reads a saved page through its original route.</summary>
    /// <remarks>Use the previous result's page size to continue its page boundaries.</remarks>
    Task<Result<PostSearchResult>> SearchListingsAsync(
        RealEstateSearchFilter filter,
        PostSearchQuery query,
        CancellationToken cancellationToken = default);
}
