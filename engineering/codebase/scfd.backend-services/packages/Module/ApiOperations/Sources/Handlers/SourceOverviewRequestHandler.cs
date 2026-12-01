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
        var (error, readable) = await SourceScopeAsync(sourceId, resolvedCaller, ct);

        if (error is not null)
            return AppResult<IReadOnlyList<SourcePostModel>>.Fail(error);

        var read = await overview.ListSourcePostsAsync(sourceId, limit, ct);

        return readable is not null && read is Result<IReadOnlyList<SourcePostModel>>.Success { Value: var posts }
            ? AppResult<IReadOnlyList<SourcePostModel>>.Ok(posts.Select(post => PostSourceTrim.Trim(post, readable)).ToArray())
            : read.ToAppResult();
    }

    public async ValueTask<AppResult<SourcePostPage>> HandleAsync(SearchSourcePostsQuery message, CancellationToken ct)
    {
        var (sourceId, query, resolvedCaller) = message;
        var (error, readable) = await SourceScopeAsync(sourceId, resolvedCaller, ct);

        if (error is not null)
            return AppResult<SourcePostPage>.Fail(error);

        var read = await overview.QuerySourcePostsAsync(sourceId, query, ct);

        return readable is not null && read is Result<SourcePostPage>.Success { Value: var page }
            ? AppResult<SourcePostPage>.Ok(page with { Items = page.Items.Select(post => PostSourceTrim.Trim(post, readable)).ToArray() })
            : read.ToAppResult();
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

    private async Task<AppError?> SourceAccessErrorAsync(Guid sourceId, CancellationToken ct, Caller? resolvedCaller) =>
        (await SourceAccessAsync(sourceId, resolvedCaller, ct)).Error;

    /// <summary>Reads whether the caller may read the source and, for a tenant reading a pool source, the pool's sources whose
    /// links it may see, so a duplicate reference to a link of another pool source stays only when that source is readable;
    /// a null set means every source.</summary>
    private async Task<(AppError? Error, HashSet<Guid>? Readable)> SourceScopeAsync(Guid sourceId, Caller? resolvedCaller, CancellationToken ct)
    {
        var (error, caller, container) = await SourceAccessAsync(sourceId, resolvedCaller, ct);

        if (caller is null || container is null)
            return (error, null);
        if (caller.IsOperator || container.Kind != ContainerKind.Pool)
            return (null, null);

        return await registry.ListSourcesAsync(container.Id, ct) is Result<IReadOnlyList<SourceModel>>.Success { Value: var sources }
            ? (null, sources.Where(source => caller.CanRead(container, source)).Select(source => source.Id).ToHashSet())
            : (RegistrationErrors.SourceNotFound(sourceId), null);
    }

    private async Task<(AppError? Error, Caller? Caller, ContainerModel? Container)> SourceAccessAsync(Guid sourceId, Caller? resolvedCaller,
        CancellationToken ct)
    {
        if (resolvedCaller is not { } caller)
            return (AppErrorFactory.Unauthorized(), null, null);
        if (await registry.GetSourceAsync(sourceId, ct) is not Result<SourceModel>.Success { Value: var source }
            || await registry.GetContainerAsync(source.ContainerId, ct) is not Result<ContainerModel>.Success { Value: var container }
            || !caller.CanRead(container, source))
            return (RegistrationErrors.SourceNotFound(sourceId), null, null);

        return (null, caller, container);
    }
}
