using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Reads;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Reads;

internal sealed class ApiRealEstateSearchBroker(HttpClient http) : IRealEstateSearchBroker
{
    /// <inheritdoc />
    public Task<Result<PostSearchResult>> SearchListings(RealEstateSearchFilter filter, PostSearchQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(query);

        if (!Enum.IsDefined(filter.Type) || query.Type is not null)
            return Task.FromResult(Result<PostSearchResult>.Fail(
                AppErrorFactory.Validation("Choose a valid listing category for the real-estate search.")));

        return ScfdDataHttp.SendAsync<PostSearchResult>(http, HttpMethod.Get,
            PostSearchQueryRoute.Build(filter, query), null, cancellationToken);
    }
}
