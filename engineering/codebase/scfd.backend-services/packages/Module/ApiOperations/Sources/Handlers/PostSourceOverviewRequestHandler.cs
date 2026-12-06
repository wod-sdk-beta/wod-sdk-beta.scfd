using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Handlers;

internal sealed class PostSourceOverviewRequestHandler(IPostSourceOverviewBroker overview, IRegistrationBroker registry)
    : IQueryHandler<ListPostSourceOverviewsQuery, AppResult<IReadOnlyList<PostSourceOverviewModel>>>,
        IQueryHandler<GetPostSourceSummaryQuery, AppResult<PostSourceSummaryModel>>,
        IQueryHandler<ListPostSourcePostsQuery, AppResult<IReadOnlyList<PostSourcePostModel>>>,
        IQueryHandler<SearchPostSourcePostsQuery, AppResult<PostSourcePostPage>>,
        IQueryHandler<ListProcessedPostSourcePostsQuery, AppResult<PostSourceProcessedPage>>,
        IQueryHandler<GetProcessedPostSourcePostQuery, AppResult<PostSourceProcessedPostDetailsModel>>,
        IQueryHandler<ListPostRevisionsQuery, AppResult<IReadOnlyList<PostRevisionModel>>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PostSourceOverviewModel>>> HandleAsync(ListPostSourceOverviewsQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<PostSourceOverviewModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.ListOverviewAsync(ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourceSummaryModel>> HandleAsync(GetPostSourceSummaryQuery message, CancellationToken ct)
    {
        var (postSourceId, resolvedCaller) = message;

        if (await PostSourceAccessErrorAsync(postSourceId, resolvedCaller, ct) is { } error)
            return AppResult<PostSourceSummaryModel>.Fail(error);

        return (await overview.GetSummaryAsync(postSourceId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<PostSourcePostModel>>> HandleAsync(ListPostSourcePostsQuery message, CancellationToken ct)
    {
        var (postSourceId, limit, resolvedCaller) = message;

        if (await PostSourceAccessErrorAsync(postSourceId, resolvedCaller, ct) is { } error)
            return AppResult<IReadOnlyList<PostSourcePostModel>>.Fail(error);

        return (await overview.ListPostSourcePostsAsync(postSourceId, limit, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourcePostPage>> HandleAsync(SearchPostSourcePostsQuery message, CancellationToken ct)
    {
        var (postSourceId, query, resolvedCaller) = message;

        if (await PostSourceAccessErrorAsync(postSourceId, resolvedCaller, ct) is { } error)
            return AppResult<PostSourcePostPage>.Fail(error);

        return (await overview.QueryPostSourcePostsAsync(postSourceId, query, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourceProcessedPage>> HandleAsync(ListProcessedPostSourcePostsQuery message, CancellationToken ct)
    {
        var (postSourceId, query, resolvedCaller) = message;

        if (await PostSourceAccessErrorAsync(postSourceId, resolvedCaller, ct) is { } error)
            return AppResult<PostSourceProcessedPage>.Fail(error);

        return (await overview.QueryPostSourceProcessedAsync(postSourceId, query, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSourceProcessedPostDetailsModel>> HandleAsync(GetProcessedPostSourcePostQuery message, CancellationToken ct)
    {
        var (postSourceId, postId, resolvedCaller) = message;

        if (await PostSourceAccessErrorAsync(postSourceId, resolvedCaller, ct) is { } error)
            return AppResult<PostSourceProcessedPostDetailsModel>.Fail(error);

        return (await overview.GetPostSourceProcessedPostAsync(postSourceId, postId, ct)).ToAppResult();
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
    private async Task<AppError?> PostSourceAccessErrorAsync(Guid postSourceId, Caller? resolvedCaller, CancellationToken ct)
    {
        if (resolvedCaller is null)
            return AppErrorFactory.Unauthorized();

        return await registry.GetPostSourceAsync(postSourceId, ct) is Result<PostSourceModel>.Success
            ? null : RegistrationErrors.PostSourceNotFound(postSourceId);
    }
}
