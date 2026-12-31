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

internal sealed class ContentSourceCatalogRequestHandler(ContentSourceCatalogBroker catalog)
    : IQueryHandler<CatalogContentSourceGetAllQuery, AppResult<IReadOnlyList<CatalogContentSourceModel>>>,
        ICommandHandler<SwitchCatalogContentSourceCommand, AppResult<CatalogContentSourceModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<IReadOnlyList<CatalogContentSourceModel>>> HandleAsync(CatalogContentSourceGetAllQuery message, CancellationToken ct)
    {
        return AppResult<IReadOnlyList<CatalogContentSourceModel>>.Ok(await catalog.GetAllAsync(ct));
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<CatalogContentSourceModel>> HandleAsync(SwitchCatalogContentSourceCommand message, CancellationToken ct)
    {
        return (await catalog.SwitchAsync(message.Key, message.IsTurnedOn, message.UpdatedBy, ct)).ToAppResult();
    }
}
