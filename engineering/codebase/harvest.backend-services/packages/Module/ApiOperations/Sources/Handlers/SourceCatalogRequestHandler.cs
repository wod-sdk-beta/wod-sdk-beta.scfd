using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Sources.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Sources.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Sources.Handlers;

internal sealed class SourceCatalogRequestHandler(SourceCatalogBroker catalog)
    : IQueryHandler<ListSourceCatalogQuery, AppResult<IReadOnlyList<CatalogSourceModel>>>,
        ICommandHandler<SwitchCatalogSourceCommand, AppResult<CatalogSourceModel>>
{
    public async ValueTask<AppResult<IReadOnlyList<CatalogSourceModel>>> HandleAsync(ListSourceCatalogQuery message, CancellationToken ct)
    {
        return AppResult<IReadOnlyList<CatalogSourceModel>>.Ok(await catalog.ListAsync(ct));
    }

    public async ValueTask<AppResult<CatalogSourceModel>> HandleAsync(SwitchCatalogSourceCommand message, CancellationToken ct)
    {
        return (await catalog.SwitchAsync(message.Key, message.TurnedOn, message.ChangedBy, ct)).ToAppResult();
    }
}
