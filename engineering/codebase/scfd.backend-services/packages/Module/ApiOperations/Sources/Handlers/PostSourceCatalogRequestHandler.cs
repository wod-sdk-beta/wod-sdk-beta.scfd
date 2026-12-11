using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Commands;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Handlers;

internal sealed class PostSourceCatalogRequestHandler(PostSourceCatalogBroker catalog)
    : IQueryHandler<ListPostSourceCatalogQuery, AppResult<IReadOnlyList<CatalogPostSourceModel>>>,
        ICommandHandler<SwitchCatalogPostSourceCommand, AppResult<CatalogPostSourceModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<CatalogPostSourceModel>>> HandleAsync(ListPostSourceCatalogQuery message, CancellationToken ct)
    {
        return AppResult<IReadOnlyList<CatalogPostSourceModel>>.Ok(await catalog.ListAsync(ct));
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CatalogPostSourceModel>> HandleAsync(SwitchCatalogPostSourceCommand message, CancellationToken ct)
    {
        return (await catalog.SwitchAsync(message.Key, message.IsTurnedOn, message.UpdatedBy, ct)).ToAppResult();
    }
}
