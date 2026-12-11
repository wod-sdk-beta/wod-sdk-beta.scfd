using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Results;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Queries;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Commands;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoPostSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ApiOperations.Ocharo.Handlers;

internal sealed class OcharoRequestHandler(OcharoPostSourceProvisioner provisioner)
    : IQueryHandler<ListOcharoPostSourcePresetsQuery, AppResult<IReadOnlyList<OcharoPostSourcePreset>>>,
        IQueryHandler<ReadOcharoPostSourceRegistryQuery, AppResult<OcharoPostSourceRegistry>>,
        ICommandHandler<SetUpOcharoPostSourcesCommand, AppResult<OcharoSetup>>
{
    /// <inheritdoc />
    public ValueTask<AppResult<IReadOnlyList<OcharoPostSourcePreset>>> HandleAsync(ListOcharoPostSourcePresetsQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<IReadOnlyList<OcharoPostSourcePreset>>.Ok([.. OcharoPostSourcePreset.All, OcharoPostSourcePreset.Instagram]));
    }

    /// <inheritdoc />
    public ValueTask<AppResult<OcharoPostSourceRegistry>> HandleAsync(ReadOcharoPostSourceRegistryQuery message, CancellationToken ct)
    {
        return ValueTask.FromResult(AppResult<OcharoPostSourceRegistry>.Ok(OcharoPostSourceRegistry.Current));
    }

    /// <inheritdoc />
    public async ValueTask<AppResult<OcharoSetup>> HandleAsync(SetUpOcharoPostSourcesCommand message, CancellationToken cancellationToken)
    {
        var request = message.Request;

        return (await provisioner.EnsureAsync(request.ShouldEnableSchedules, cancellationToken, request.ShouldIncludeInstagram, request.PostPublisherIds,
            selector: request.ShouldSetSelector, selectorReset: request.ShouldResetSelector)).ToAppResult();
    }
}
