using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Sources.Handlers;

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
