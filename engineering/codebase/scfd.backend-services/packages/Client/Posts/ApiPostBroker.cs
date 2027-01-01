using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Posts;

/// <summary>Integrates the post store over the SCFD service's operator and read routes.</summary>
internal sealed class ApiPostBroker(HttpClient http) : IPostBroker
{
    /// <inheritdoc />
    public Task<Result<CaptureSaveResult>> SaveCaptureAsync(
        Guid contentSourceId,
        Guid? runId,
        Capture capture,
        PostEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<CaptureSaveResult>(http, HttpMethod.Post, $"{PostRouteConstants.Posts}/{PostRouteConstants.Captures}",
            new SaveCaptureRequest { ContentSourceId = contentSourceId, RunId = runId, Capture = capture, Envelope = envelope }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PostModel>> ObserveLinkAsync(
        Guid contentSourceId,
        LinkObservation observation,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PostModel>(http, HttpMethod.Post, $"{PostRouteConstants.Posts}/{PostRouteConstants.Observations}",
            new LinkObservationRequest { ContentSourceId = contentSourceId, RunId = runId, Observation = observation }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PostModel>> GetPostAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PostModel>(http, HttpMethod.Get, PostRouteConstants.ById(postId), null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostModel>>> GetAllPostsAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<PostModel>>(http, HttpMethod.Get, $"{PostRouteConstants.Posts}?{PostRouteConstants.LimitParameter}={limit}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PostMergeModel>> MergeAsync(
        Guid survivorId,
        Guid loserId,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PostMergeModel>(http, HttpMethod.Post, PostRouteConstants.Merges,
            new MergePostsRequest { SurvivorId = survivorId, LoserId = loserId }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PostMergeModel>> UnmergeAsync(Guid mergeId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PostMergeModel>(http, HttpMethod.Delete, $"{PostRouteConstants.Merges}/{mergeId}", null, cancellationToken);
    }
}
