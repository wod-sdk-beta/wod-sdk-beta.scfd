using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Handlers;

internal sealed class SearchRequestHandler(IPostSearchService search)
    : IQueryHandler<PostSearchStartQuery, AppResult<PostSearchResult>>,
        IQueryHandler<PostSearchReadSavedPageQuery, AppResult<PostSearchResult>>,
        IQueryHandler<GetAllSearchContentSourcesQuery, AppResult<PostSearchSources>>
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
    public async ValueTask<AppResult<PostSearchSources>> HandleAsync(GetAllSearchContentSourcesQuery query, CancellationToken ct)
    {
        if (!IsKnown(query.Caller))
            return AppResult<PostSearchSources>.Fail(AppErrorFactory.Unauthorized());

        return (await search.GetAllContentSources(ct)).ToAppResult();
    }

    // Route scopes are the only limit: any caller that reached this handler reads the whole pool.
    private static bool IsKnown(Caller? caller) => caller is not null && (caller.IsOperator || caller.TenantId is not null);
}
