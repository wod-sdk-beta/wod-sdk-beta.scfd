using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Handlers;

internal sealed class AvailableContentSourcesRequestHandler(IContentSourceDirectoryBroker directory)
    : IQueryHandler<AvailableContentSourceGetAllQuery, AppResult<PostSearchSources>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<PostSearchSources>> HandleAsync(AvailableContentSourceGetAllQuery query, CancellationToken ct)
    {
        // Route scopes are the only limit: any known caller reads the whole pool.
        if (query.Caller is not { } caller || !caller.IsOperator && caller.TenantId is null)
            return AppResult<PostSearchSources>.Fail(AppErrorFactory.Unauthorized());

        return (await directory.GetAvailableContentSourcesAsync(ct)).ToAppResult();
    }
}
