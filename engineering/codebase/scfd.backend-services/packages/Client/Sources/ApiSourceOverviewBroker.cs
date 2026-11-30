using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Sources;

/// <summary>Reads the console's Sources area over the running SCFD service.</summary>
internal sealed class ApiSourceOverviewBroker(HttpClient http) : ISourceOverviewBroker
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SourceOverviewModel>>> ListOverviewAsync(Guid containerId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<SourceOverviewModel>>(http, HttpMethod.Get,
            $"{SourceRouteConstants.Overview}?{RegistrationRouteConstants.ContainerIdParameter}={containerId}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<SourceSummaryModel>> GetSummaryAsync(Guid sourceId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SourceSummaryModel>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.Sources}/{sourceId}/{SourceRouteConstants.Summary}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<SourcePostModel>>> ListSourcePostsAsync(Guid sourceId, int limit = SourceConstants.DefaultPostsLimit, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<SourcePostModel>>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.Sources}/{sourceId}/{SourceRouteConstants.Posts}?{SourceRouteConstants.LimitParameter}={limit}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<SourcePostPage>> QuerySourcePostsAsync(Guid sourceId, SourcePostQuery query, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SourcePostPage>(http, HttpMethod.Post,
            $"{RegistrationRouteConstants.Sources}/{sourceId}/{SourceRouteConstants.PostQuery}", query, cancellationToken);

    /// <inheritdoc />
    public Task<Result<SourceProcessedPage>> QuerySourceProcessedAsync(Guid sourceId, SourceProcessedQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ScfdDataHttp.SendAsync<SourceProcessedPage>(http, HttpMethod.Post,
            $"{RegistrationRouteConstants.Sources}/{sourceId}/{SourceRouteConstants.ProcessedQuery}", query, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<SourceProcessedPostDetailsModel>> GetSourceProcessedPostAsync(Guid sourceId, Guid postId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<SourceProcessedPostDetailsModel>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.Sources}/{sourceId}/{SourceRouteConstants.Processed}/{postId}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostRevisionModel>>> ListPostRevisionsAsync(Guid containerId, Guid postId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<PostRevisionModel>>(http, HttpMethod.Get,
            $"{PostRouteConstants.Posts}/{postId}/{SourceRouteConstants.Revisions}?{RegistrationRouteConstants.ContainerIdParameter}={containerId}",
            null, cancellationToken);
}
