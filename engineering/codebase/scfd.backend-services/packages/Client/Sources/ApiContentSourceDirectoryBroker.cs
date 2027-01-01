using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Sources;

/// <summary>Integrates the directory of available sources over the SCFD API.</summary>
internal sealed class ApiContentSourceDirectoryBroker(HttpClient http) : IContentSourceDirectoryBroker
{
    /// <inheritdoc />
    public Task<Result<PostSearchSources>> GetAvailableContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PostSearchSources>(http, HttpMethod.Get, PostSearchRouteConstants.ContentSources, null, cancellationToken);
    }
}
