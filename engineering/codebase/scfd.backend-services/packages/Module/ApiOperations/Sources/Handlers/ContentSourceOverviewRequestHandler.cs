using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Handlers;

internal sealed class ContentSourceOverviewRequestHandler(IContentSourceOverviewBroker overview)
    : IQueryHandler<ContentSourceOverviewGetAllQuery, AppResult<IReadOnlyList<ContentSourceOverviewModel>>>,
        IQueryHandler<GetContentSourceSummaryQuery, AppResult<ContentSourceSummaryModel>>,
        IQueryHandler<ContentSourcePostGetAllQuery, AppResult<IReadOnlyList<ContentSourcePostModel>>>,
        IQueryHandler<SearchContentSourcePostsQuery, AppResult<ContentSourcePostPage>>,
        IQueryHandler<ProcessedContentSourcePostGetAllQuery, AppResult<ContentSourceProcessedPage>>,
        IQueryHandler<GetProcessedContentSourcePostQuery, AppResult<ContentSourceProcessedPostDetailsModel>>,
        IQueryHandler<PostRevisionGetAllQuery, AppResult<IReadOnlyList<PostRevisionModel>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<ContentSourceOverviewModel>>> HandleAsync(ContentSourceOverviewGetAllQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<ContentSourceOverviewModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.GetAllOverviewsAsync(ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceSummaryModel>> HandleAsync(GetContentSourceSummaryQuery message, CancellationToken ct)
    {
        var (contentSourceId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<ContentSourceSummaryModel>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.GetSummaryAsync(contentSourceId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<ContentSourcePostModel>>> HandleAsync(ContentSourcePostGetAllQuery message, CancellationToken ct)
    {
        var (contentSourceId, limit, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<ContentSourcePostModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.GetAllContentSourcePostsAsync(contentSourceId, limit, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourcePostPage>> HandleAsync(SearchContentSourcePostsQuery message, CancellationToken ct)
    {
        var (contentSourceId, query, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<ContentSourcePostPage>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.QueryContentSourcePostsAsync(contentSourceId, query, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceProcessedPage>> HandleAsync(ProcessedContentSourcePostGetAllQuery message, CancellationToken ct)
    {
        var (contentSourceId, query, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<ContentSourceProcessedPage>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.QueryContentSourceProcessedAsync(contentSourceId, query, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceProcessedPostDetailsModel>> HandleAsync(GetProcessedContentSourcePostQuery message, CancellationToken ct)
    {
        var (contentSourceId, postId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<ContentSourceProcessedPostDetailsModel>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.GetContentSourceProcessedPostAsync(contentSourceId, postId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PostRevisionModel>>> HandleAsync(PostRevisionGetAllQuery message, CancellationToken ct)
    {
        var (postId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.GetAllPostRevisionsAsync(postId, ct)).ToAppResult();
    }
}
