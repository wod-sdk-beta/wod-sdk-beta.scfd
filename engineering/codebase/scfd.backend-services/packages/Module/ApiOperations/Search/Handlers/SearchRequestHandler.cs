using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Handlers;

internal sealed class SearchRequestHandler(IPostSearchService search, IOptions<ScfdModuleOptions> options)
    : IQueryHandler<PostSearchStartQuery, AppResult<PostSearchResult>>,
        IQueryHandler<PostSearchReadSavedPageQuery, AppResult<PostSearchResult>>,
        IQueryHandler<GetAllSearchPostSourcesQuery, AppResult<PostSearchSources>>,
        ICommandHandler<IndexSearchPostsCommand, AppResult<PostSearchIndexed>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchResult>> HandleAsync(PostSearchStartQuery query, CancellationToken ct)
    {
        if (!IsKnown(query.Caller))
            return AppResult<PostSearchResult>.Fail(AppErrorFactory.Unauthorized());

        var tenantId = query.Caller!.IsOperator ? null : query.Caller.TenantId;
        return (await search.StartSearchAsync(query, tenantId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchResult>> HandleAsync(PostSearchReadSavedPageQuery query, CancellationToken ct)
    {
        if (!IsKnown(query.Caller))
            return AppResult<PostSearchResult>.Fail(AppErrorFactory.Unauthorized());

        var tenantId = query.Caller!.IsOperator ? null : query.Caller.TenantId;
        return (await search.ReadSavedPageAsync(query, tenantId, ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchSources>> HandleAsync(GetAllSearchPostSourcesQuery query, CancellationToken ct)
    {
        if (!IsKnown(query.Caller))
            return AppResult<PostSearchSources>.Fail(AppErrorFactory.Unauthorized());

        return (await search.GetAllPostSources(ct)).ToAppResult();
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchIndexed>> HandleAsync(IndexSearchPostsCommand command, CancellationToken ct)
    {
        if (!IsKnown(command.Caller))
            return AppResult<PostSearchIndexed>.Fail(AppErrorFactory.Unauthorized());

        if (!options.Value.EmbeddingsEnabled)
            return AppResult<PostSearchIndexed>.Fail(AppErrorFactory.Forbidden("Embeddings are disabled for this instance."));

        return (await search.IndexAsync(command.Limit, command.ListingsOnly, ct)).ToAppResult();
    }

    // Route scopes are the only limit: any caller that reached this handler reads the whole pool.
    private static bool IsKnown(Caller? caller) => caller is not null && (caller.IsOperator || caller.TenantId is not null);
}
