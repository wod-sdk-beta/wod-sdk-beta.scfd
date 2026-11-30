using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Ocharo;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Results;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Queries;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.HarvestAdapters.Module.ApiOperations.Ocharo.Handlers;

internal sealed class OcharoRequestHandler(OcharoSourceProvisioner provisioner)
    : IQueryHandler<ListOcharoSourcePresetsQuery, AppResult<IReadOnlyList<OcharoSourcePreset>>>,
        IQueryHandler<ReadOcharoSourceRegistryQuery, AppResult<OcharoSourceRegistry>>,
        ICommandHandler<SetUpOcharoSourcesCommand, AppResult<OcharoSetup>>
{
    public ValueTask<AppResult<IReadOnlyList<OcharoSourcePreset>>> HandleAsync(ListOcharoSourcePresetsQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<IReadOnlyList<OcharoSourcePreset>>.Ok([.. OcharoSourcePreset.All, OcharoSourcePreset.Instagram]));
    }

    public ValueTask<AppResult<OcharoSourceRegistry>> HandleAsync(ReadOcharoSourceRegistryQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<OcharoSourceRegistry>.Ok(OcharoSourceRegistry.Current));
    }

    public async ValueTask<AppResult<OcharoSetup>> HandleAsync(SetUpOcharoSourcesCommand message, CancellationToken cancellationToken)
    {
        var request = message.Request;

        return (await provisioner.EnsureAsync(request.EnableSchedules, cancellationToken, request.IncludeInstagram, request.GroupIds,
            selector: request.Selector, selectorReset: request.SelectorReset)).ToAppResult();
    }
}
