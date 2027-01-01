using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Posts;

/// <summary>Reads capture processing evidence through the authenticated service.</summary>
internal sealed class ApiPostProcessingBroker(HttpClient http) : IPostProcessingBroker
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostProcessingModel>>> GetAllAsync(
        Guid postId,
        int limit = 50,
        Guid? contentSourceId = null,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<PostProcessingModel>>(http, HttpMethod.Get,
            $"{PostRouteConstants.Posts}/{postId}/{PostRouteConstants.Processing}?{PostRouteConstants.LimitParameter}={limit}"
            + (contentSourceId is { } source ? $"&{PostRouteConstants.ContentSourceIdParameter}={source}" : ""), null, cancellationToken);
    }
}
