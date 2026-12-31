using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Commands;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Handlers;

internal sealed class OcharoRequestHandler(OcharoContentSourceProvisioner provisioner)
    : IQueryHandler<OcharoContentSourcePresetGetAllQuery, AppResult<IReadOnlyList<OcharoContentSourcePreset>>>,
        IQueryHandler<ReadOcharoContentSourceRegistryQuery, AppResult<OcharoContentSourceRegistry>>,
        ICommandHandler<SetUpOcharoContentSourcesCommand, AppResult<OcharoSetup>>
{
    /// <inheritdoc />
    public ValueTask<AppResult<IReadOnlyList<OcharoContentSourcePreset>>> HandleAsync(OcharoContentSourcePresetGetAllQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<IReadOnlyList<OcharoContentSourcePreset>>.Ok([.. OcharoContentSourcePreset.All, OcharoContentSourcePreset.Instagram]));
    }

    /// <inheritdoc />
    public ValueTask<AppResult<OcharoContentSourceRegistry>> HandleAsync(ReadOcharoContentSourceRegistryQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<OcharoContentSourceRegistry>.Ok(OcharoContentSourceRegistry.Current));
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<OcharoSetup>> HandleAsync(SetUpOcharoContentSourcesCommand message, CancellationToken cancellationToken)
    {
        var request = message.Request;

        return (await provisioner.EnsureAsync(request.ShouldEnableSchedules, cancellationToken, request.ShouldIncludeInstagram, request.ContentPublisherIds,
            selector: request.ShouldSetSelector, selectorReset: request.ShouldResetSelector)).ToAppResult();
    }
}
