using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Sources;

/// <summary>Reads the console's Sources area over the running SCFD service.</summary>
internal sealed class ApiContentSourceOverviewBroker(HttpClient http) : IContentSourceOverviewBroker
{
    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentSourceOverviewModel>>> GetAllOverviewsAsync(CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<ContentSourceOverviewModel>>(http, HttpMethod.Get,
            $"{ContentSourceRouteConstants.Overview}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceSummaryModel>> GetSummaryAsync(Guid contentSourceId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<ContentSourceSummaryModel>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.ContentSources}/{contentSourceId}/{ContentSourceRouteConstants.Summary}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<ContentSourcePostModel>>> GetAllContentSourcePostsAsync(
        Guid contentSourceId,
        int limit = PostQueryConstants.DefaultPostsLimit,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<ContentSourcePostModel>>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.ContentSources}/{contentSourceId}/{ContentSourceRouteConstants.Posts}?{ContentSourceRouteConstants.LimitParameter}={limit}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ContentSourcePostPage>> QueryContentSourcePostsAsync(
        Guid contentSourceId,
        ContentSourcePostQuery query,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<ContentSourcePostPage>(http, HttpMethod.Post,
            $"{RegistrationRouteConstants.ContentSources}/{contentSourceId}/{ContentSourceRouteConstants.PostQuery}", query, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceProcessedPage>> QueryContentSourceProcessedAsync(
        Guid contentSourceId,
        ContentSourceProcessedQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ScfdDataHttp.SendAsync<ContentSourceProcessedPage>(http, HttpMethod.Post,
            $"{RegistrationRouteConstants.ContentSources}/{contentSourceId}/{ContentSourceRouteConstants.ProcessedQuery}", query, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceProcessedPostDetailsModel>> GetContentSourceProcessedPostAsync(
        Guid contentSourceId,
        Guid postId,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<ContentSourceProcessedPostDetailsModel>(http, HttpMethod.Get,
            $"{RegistrationRouteConstants.ContentSources}/{contentSourceId}/{ContentSourceRouteConstants.Processed}/{postId}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<PostRevisionModel>>> GetAllPostRevisionsAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<PostRevisionModel>>(http, HttpMethod.Get,
            $"{PostRouteConstants.Posts}/{postId}/{ContentSourceRouteConstants.Revisions}",
            null, cancellationToken);
    }
}
