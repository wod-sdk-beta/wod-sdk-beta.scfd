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

internal sealed class SourceOverviewRequestHandler(ISourceOverviewBroker overview, IRegistrationBroker registry)
    : IQueryHandler<ListSourceOverviewsQuery, AppResult<IReadOnlyList<SourceOverviewModel>>>,
        IQueryHandler<GetSourceSummaryQuery, AppResult<SourceSummaryModel>>,
        IQueryHandler<ListSourcePostsQuery, AppResult<IReadOnlyList<SourcePostModel>>>,
        IQueryHandler<SearchSourcePostsQuery, AppResult<SourcePostPage>>,
        IQueryHandler<ListProcessedSourcePostsQuery, AppResult<SourceProcessedPage>>,
        IQueryHandler<GetProcessedSourcePostQuery, AppResult<SourceProcessedPostDetailsModel>>,
        IQueryHandler<ListPostRevisionsQuery, AppResult<IReadOnlyList<PostRevisionModel>>>
{
    public async ValueTask<AppResult<IReadOnlyList<SourceOverviewModel>>> HandleAsync(ListSourceOverviewsQuery message, CancellationToken ct)
    {
        if (message.Caller is null)
            return AppResult<IReadOnlyList<SourceOverviewModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.ListOverviewAsync(ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceSummaryModel>> HandleAsync(GetSourceSummaryQuery message, CancellationToken ct)
    {
        var (sourceId, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, resolvedCaller, ct) is { } error)
            return AppResult<SourceSummaryModel>.Fail(error);

        return (await overview.GetSummaryAsync(sourceId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<SourcePostModel>>> HandleAsync(ListSourcePostsQuery message, CancellationToken ct)
    {
        var (sourceId, limit, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, resolvedCaller, ct) is { } error)
            return AppResult<IReadOnlyList<SourcePostModel>>.Fail(error);

        return (await overview.ListSourcePostsAsync(sourceId, limit, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourcePostPage>> HandleAsync(SearchSourcePostsQuery message, CancellationToken ct)
    {
        var (sourceId, query, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, resolvedCaller, ct) is { } error)
            return AppResult<SourcePostPage>.Fail(error);

        return (await overview.QuerySourcePostsAsync(sourceId, query, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceProcessedPage>> HandleAsync(ListProcessedSourcePostsQuery message, CancellationToken ct)
    {
        var (sourceId, query, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, resolvedCaller, ct) is { } error)
            return AppResult<SourceProcessedPage>.Fail(error);

        return (await overview.QuerySourceProcessedAsync(sourceId, query, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceProcessedPostDetailsModel>> HandleAsync(GetProcessedSourcePostQuery message, CancellationToken ct)
    {
        var (sourceId, postId, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, resolvedCaller, ct) is { } error)
            return AppResult<SourceProcessedPostDetailsModel>.Fail(error);

        return (await overview.GetSourceProcessedPostAsync(sourceId, postId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<PostRevisionModel>>> HandleAsync(ListPostRevisionsQuery message, CancellationToken ct)
    {
        var (postId, resolvedCaller) = message;

        if (resolvedCaller is null)
            return AppResult<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.Unauthorized());

        return (await overview.ListPostRevisionsAsync(postId, ct)).ToAppResult();
    }

    // Route scopes are the only limit on reading the pool; a source the registry does not hold answers as missing.
    private async Task<AppError?> SourceAccessErrorAsync(Guid sourceId, Caller? resolvedCaller, CancellationToken ct)
    {
        if (resolvedCaller is null)
            return AppErrorFactory.Unauthorized();

        return await registry.GetSourceAsync(sourceId, ct) is Result<SourceModel>.Success
            ? null : RegistrationErrors.SourceNotFound(sourceId);
    }
}
