using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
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
        var (containerId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<IReadOnlyList<SourceOverviewModel>>.Fail(AppErrorFactory.Unauthorized());
        if (await registry.GetContainerAsync(containerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container))
            return AppResult<IReadOnlyList<SourceOverviewModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        var read = await overview.ListOverviewAsync(containerId, ct);

        if (caller.IsOperator || container.Kind != ContainerKind.Pool
            || read is not Result<IReadOnlyList<SourceOverviewModel>>.Success { Value: var rows })
            return read.ToAppResult();
        if (await registry.ListSourcesAsync(containerId, ct) is not Result<IReadOnlyList<SourceModel>>.Success { Value: var sources })
            return AppResult<IReadOnlyList<SourceOverviewModel>>.Fail(RegistrationErrors.ContainerNotFound(containerId));

        var readable = sources.Where(source => caller.CanRead(container, source)).Select(source => source.Id).ToHashSet();
        return AppResult<IReadOnlyList<SourceOverviewModel>>.Ok(rows.Where(row => readable.Contains(row.SourceId)).ToArray());
    }

    public async ValueTask<AppResult<SourceSummaryModel>> HandleAsync(GetSourceSummaryQuery message, CancellationToken ct)
    {
        var (sourceId, resolvedCaller) = message;

        // A source the caller cannot read answers as missing, so its existence never leaks to another tenant.
        if (await SourceAccessErrorAsync(sourceId, ct, resolvedCaller) is { } error)
            return AppResult<SourceSummaryModel>.Fail(error);

        return (await overview.GetSummaryAsync(sourceId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<SourcePostModel>>> HandleAsync(ListSourcePostsQuery message, CancellationToken ct)
    {
        var (sourceId, limit, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, ct, resolvedCaller) is { } error)
            return AppResult<IReadOnlyList<SourcePostModel>>.Fail(error);

        return (await overview.ListSourcePostsAsync(sourceId, limit, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourcePostPage>> HandleAsync(SearchSourcePostsQuery message, CancellationToken ct)
    {
        var (sourceId, query, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, ct, resolvedCaller) is { } error)
            return AppResult<SourcePostPage>.Fail(error);

        return (await overview.QuerySourcePostsAsync(sourceId, query, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceProcessedPage>> HandleAsync(ListProcessedSourcePostsQuery message, CancellationToken ct)
    {
        var (sourceId, query, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, ct, resolvedCaller) is { } error)
            return AppResult<SourceProcessedPage>.Fail(error);

        return (await overview.QuerySourceProcessedAsync(sourceId, query, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<SourceProcessedPostDetailsModel>> HandleAsync(GetProcessedSourcePostQuery message, CancellationToken ct)
    {
        var (sourceId, postId, resolvedCaller) = message;

        if (await SourceAccessErrorAsync(sourceId, ct, resolvedCaller) is { } error)
            return AppResult<SourceProcessedPostDetailsModel>.Fail(error);

        return (await overview.GetSourceProcessedPostAsync(sourceId, postId, ct)).ToAppResult();
    }

    public async ValueTask<AppResult<IReadOnlyList<PostRevisionModel>>> HandleAsync(ListPostRevisionsQuery message, CancellationToken ct)
    {
        var (postId, containerId, resolvedCaller) = message;

        if (resolvedCaller is not { } caller)
            return AppResult<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.Unauthorized());

        IReadOnlyList<ContainerModel> candidates;
        if (containerId is { } named)
            candidates = await registry.GetContainerAsync(named, ct) is Result<ContainerModel>.Success { Value: var container } ? [container] : [];
        else if (await registry.ListContainersAsync(null, ct) is Result<IReadOnlyList<ContainerModel>>.Success { Value: var containers })
            candidates = containers;
        else
            candidates = [];

        foreach (var candidate in candidates.Where(caller.CanRead))
            if (await overview.ListPostRevisionsAsync(candidate.Id, postId, ct) is Result<IReadOnlyList<PostRevisionModel>>.Success { Value: var revisions })
                return AppResult<IReadOnlyList<PostRevisionModel>>.Ok(revisions);

        return AppResult<IReadOnlyList<PostRevisionModel>>.Fail(AppErrorFactory.NotFound("The post was not found."));
    }

    private async Task<AppError?> SourceAccessErrorAsync(Guid sourceId, CancellationToken ct, Caller? resolvedCaller)
    {
        if (resolvedCaller is not { } caller)
            return AppErrorFactory.Unauthorized();
        if (await registry.GetSourceAsync(sourceId, ct) is not Result<SourceModel>.Success { Value: var source }
            || await registry.GetContainerAsync(source.ContainerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container, source))
            return RegistrationErrors.SourceNotFound(sourceId);

        return null;
    }
}
