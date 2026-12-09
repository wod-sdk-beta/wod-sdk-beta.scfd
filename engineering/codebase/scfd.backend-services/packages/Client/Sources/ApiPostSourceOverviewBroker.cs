using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Client.Sources;

/// <summary>Reads the console's Sources area over the running SCFD service.</summary>
internal sealed class ApiPostSourceOverviewBroker(HttpClient http) : IPostSourceOverviewBroker
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostSourceOverviewModel>>> ListOverviewAsync(CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<PostSourceOverviewModel>>(http, HttpMethod.Get,
            $"{PostSourceRouteConstants.Overview}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostSourceSummaryModel>> GetSummaryAsync(Guid postSourceId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<PostSourceSummaryModel>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.PostSources}/{postSourceId}/{PostSourceRouteConstants.Summary}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostSourcePostModel>>> ListPostSourcePostsAsync(Guid postSourceId, int limit = PostSourceConstants.DefaultPostsLimit, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<PostSourcePostModel>>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.PostSources}/{postSourceId}/{PostSourceRouteConstants.Posts}?{PostSourceRouteConstants.LimitParameter}={limit}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostSourcePostPage>> QueryPostSourcePostsAsync(Guid postSourceId, PostSourcePostQuery query, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<PostSourcePostPage>(http, HttpMethod.Post,
            $"{RegistrationRouteConstants.PostSources}/{postSourceId}/{PostSourceRouteConstants.PostQuery}", query, cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostSourceProcessedPage>> QueryPostSourceProcessedAsync(Guid postSourceId, PostSourceProcessedQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ScfdDataHttp.SendAsync<PostSourceProcessedPage>(http, HttpMethod.Post,
            $"{RegistrationRouteConstants.PostSources}/{postSourceId}/{PostSourceRouteConstants.ProcessedQuery}", query, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PostSourceProcessedPostDetailsModel>> GetPostSourceProcessedPostAsync(Guid postSourceId, Guid postId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<PostSourceProcessedPostDetailsModel>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.PostSources}/{postSourceId}/{PostSourceRouteConstants.Processed}/{postId}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostRevisionModel>>> ListPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<PostRevisionModel>>(http, HttpMethod.Get,
            $"{PostRouteConstants.Posts}/{postId}/{PostSourceRouteConstants.Revisions}",
            null, cancellationToken);
}
