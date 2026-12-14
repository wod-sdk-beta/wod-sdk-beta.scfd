using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Handlers;

internal sealed class ContentSourceOverviewRequestHandler(IContentSourceOverviewBroker overview, IRegistrationBroker registry)
    : IQueryHandler<ListContentSourceOverviewsQuery, AppResult<IReadOnlyList<ContentSourceOverviewModel>>>,
        IQueryHandler<GetContentSourceSummaryQuery, AppResult<ContentSourceSummaryModel>>,
        IQueryHandler<ListContentSourcePostsQuery, AppResult<IReadOnlyList<ContentSourcePostModel>>>,
        IQueryHandler<SearchContentSourcePostsQuery, AppResult<ContentSourcePostPage>>,
        IQueryHandler<ListProcessedContentSourcePostsQuery, AppResult<ContentSourceProcessedPage>>,
        IQueryHandler<GetProcessedContentSourcePostQuery, AppResult<ContentSourceProcessedPostDetailsModel>>,
        IQueryHandler<ListPostRevisionsQuery, AppResult<IReadOnlyList<PostRevisionModel>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<ContentSourceOverviewModel>>> HandleAsync(ListContentSourceOverviewsQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<ContentSourceOverviewModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.ListOverviewAsync(ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceSummaryModel>> HandleAsync(GetContentSourceSummaryQuery message, CancellationToken ct)
    {
        var (contentSourceId, resolvedCaller) = message;

        if (await ContentSourceAccessErrorAsync(contentSourceId, resolvedCaller, ct) is { } error)
            return AppResult<ContentSourceSummaryModel>.Fail(error);

        return (await overview.GetSummaryAsync(contentSourceId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<ContentSourcePostModel>>> HandleAsync(ListContentSourcePostsQuery message, CancellationToken ct)
    {
        var (contentSourceId, limit, resolvedCaller) = message;

        if (await ContentSourceAccessErrorAsync(contentSourceId, resolvedCaller, ct) is { } error)
            return AppResult<IReadOnlyList<ContentSourcePostModel>>.Fail(error);

        return (await overview.ListContentSourcePostsAsync(contentSourceId, limit, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourcePostPage>> HandleAsync(SearchContentSourcePostsQuery message, CancellationToken ct)
    {
        var (contentSourceId, query, resolvedCaller) = message;

        if (await ContentSourceAccessErrorAsync(contentSourceId, resolvedCaller, ct) is { } error)
            return AppResult<ContentSourcePostPage>.Fail(error);

        return (await overview.QueryContentSourcePostsAsync(contentSourceId, query, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceProcessedPage>> HandleAsync(ListProcessedContentSourcePostsQuery message, CancellationToken ct)
    {
        var (contentSourceId, query, resolvedCaller) = message;

        if (await ContentSourceAccessErrorAsync(contentSourceId, resolvedCaller, ct) is { } error)
            return AppResult<ContentSourceProcessedPage>.Fail(error);

        return (await overview.QueryContentSourceProcessedAsync(contentSourceId, query, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<ContentSourceProcessedPostDetailsModel>> HandleAsync(GetProcessedContentSourcePostQuery message, CancellationToken ct)
    {
        var (contentSourceId, postId, resolvedCaller) = message;

        if (await ContentSourceAccessErrorAsync(contentSourceId, resolvedCaller, ct) is { } error)
            return AppResult<ContentSourceProcessedPostDetailsModel>.Fail(error);

        return (await overview.GetContentSourceProcessedPostAsync(contentSourceId, postId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PostRevisionModel>>> HandleAsync(ListPostRevisionsQuery message, CancellationToken ct)
    {
        var (postId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.ListPostRevisionsAsync(postId, ct)).ToAppResult();
    }

    // Route scopes are the only limit on reading the pool; a source the registry does not hold answers as missing.
    private async Task<AppError?> ContentSourceAccessErrorAsync(Guid contentSourceId, Caller? resolvedCaller, CancellationToken ct)
    {
        if (resolvedCaller is null)
            return AppErrorFactory.Unauthorized();

        return await registry.GetContentSourceAsync(contentSourceId, ct) is Result<ContentSourceModel>.Success
            ? null : RegistrationErrors.ContentSourceNotFound(contentSourceId);
    }
}
