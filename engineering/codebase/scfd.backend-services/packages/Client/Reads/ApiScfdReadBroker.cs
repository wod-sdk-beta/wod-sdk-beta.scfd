using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Reads;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Reads;

/// <summary>Integrates the source directory and post reads over the SCFD API.</summary>
internal sealed class ApiScfdReadBroker(HttpClient http) : IScfdReadBroker
{
    /// <inheritdoc />
    public Task<Result<PostSearchSources>> GetAllSources(Guid containerId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<PostSearchSources>(http, HttpMethod.Get,
            $"{PostSearchRouteConstants.Sources}?{RegistrationRouteConstants.ContainerIdParameter}={containerId:D}",
            null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostModel>> GetPostById(Guid containerId, Guid postId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<PostModel>(http, HttpMethod.Get, PostRouteConstants.ById(containerId, postId), null, cancellationToken);

}
