using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Reads;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Reads;

/// <summary>Integrates the source directory and post reads over the SCFD API.</summary>
internal sealed class ApiScfdReadBroker(HttpClient http) : IScfdReadBroker
{
    /// <inheritdoc />
    public Task<Result<PostSearchSources>> GetAllContentSources(CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<PostSearchSources>(http, HttpMethod.Get,
            $"{PostSearchRouteConstants.ContentSources}",
            null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostModel>> GetPostById(Guid postId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<PostModel>(http, HttpMethod.Get, PostRouteConstants.ById(postId), null, cancellationToken);

}
