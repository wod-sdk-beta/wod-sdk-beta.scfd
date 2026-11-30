using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Commands;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Handlers;

internal sealed class SearchRequestHandler(IPostSearchService search, IRegistrationBroker registry)
    : IQueryHandler<PostSearchStartQuery, AppResult<PostSearchResult>>,
        IQueryHandler<PostSearchReadSavedPageQuery, AppResult<PostSearchResult>>,
        IQueryHandler<GetAllSearchSourcesQuery, AppResult<PostSearchSources>>,
        ICommandHandler<IndexSearchPostsCommand, AppResult<PostSearchIndexed>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchResult>> HandleAsync(PostSearchStartQuery query, CancellationToken ct)
    {
        var access = await ReadContainerAsync(query.ContainerId, query.Caller, ct);

        if (access is not Result<ContainerModel>.Success success)
        {
            return AppResult<PostSearchResult>.Fail(((Result<ContainerModel>.Failure)access).Error);
        }

        var tenantId = query.Caller!.IsOperator ? null : query.Caller.TenantId;
        return (await search.StartSearchAsync(query, tenantId, success.Value.EmbeddingsEnabled, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchResult>> HandleAsync(PostSearchReadSavedPageQuery query, CancellationToken ct)
    {
        var access = await ReadContainerAsync(query.ContainerId, query.Caller, ct);

        if (access is Result<ContainerModel>.Failure failure)
        {
            return AppResult<PostSearchResult>.Fail(failure.Error);
        }

        var tenantId = query.Caller!.IsOperator ? null : query.Caller.TenantId;
        return (await search.ReadSavedPageAsync(query, tenantId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchSources>> HandleAsync(GetAllSearchSourcesQuery query, CancellationToken ct)
    {
        var access = await ReadContainerAsync(query.ContainerId, query.Caller, ct);

        if (access is not Result<ContainerModel>.Success success)
        {
            return AppResult<PostSearchSources>.Fail(((Result<ContainerModel>.Failure)access).Error);
        }

        return (await search.GetAllSources(success.Value, sharedOnly: !query.Caller!.IsOperator, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchIndexed>> HandleAsync(IndexSearchPostsCommand command, CancellationToken ct)
    {
        var access = await ReadContainerAsync(command.ContainerId, command.Caller, ct);

        if (access is not Result<ContainerModel>.Success success)
        {
            return AppResult<PostSearchIndexed>.Fail(((Result<ContainerModel>.Failure)access).Error);
        }

        if (!success.Value.EmbeddingsEnabled)
        {
            return AppResult<PostSearchIndexed>.Fail(AppErrorFactory.Forbidden("Embeddings are disabled for the container."));
        }

        return (await search.IndexAsync(command.ContainerId, command.Limit, command.ListingsOnly, ct)).ToAppResult();
    }

    private async Task<Result<ContainerModel>> ReadContainerAsync(Guid containerId, Caller? caller, CancellationToken ct)
    {
        if (caller is null || !caller.IsOperator && caller.TenantId is null)
        {
            return Result<ContainerModel>.Fail(AppErrorFactory.Unauthorized());
        }

        if (await registry.GetContainerAsync(containerId, ct) is not Result<ContainerModel>.Success
            { Value: { State: ContainerState.Active } container } || !caller.CanRead(container))
        {
            return Result<ContainerModel>.Fail(RegistrationErrors.ContainerNotFound(containerId));
        }

        return Result<ContainerModel>.Ok(container);
    }
}
