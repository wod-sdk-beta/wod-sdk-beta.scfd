using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Posts;

/// <summary>Reads capture processing evidence through the authenticated service.</summary>
internal sealed class ApiPostProcessingBroker(HttpClient http) : IPostProcessingBroker
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostProcessingModel>>> ListAsync(Guid postId, int limit = 50,
        Guid? postSourceId = null, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<PostProcessingModel>>(http, HttpMethod.Get,
            $"{PostRouteConstants.Posts}/{postId}/processing?limit={limit}"
            + (postSourceId is { } source ? $"&postSourceId={source}" : ""), null, cancellationToken);
}
