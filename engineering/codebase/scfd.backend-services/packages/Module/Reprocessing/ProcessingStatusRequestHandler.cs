using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Mediator.Cqrs;
using WoD.Sdk.Beta.Be.Mediator.Result;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

// Every host that scans this assembly builds this handler, and not every one composes the re-run broker; all have the store.
internal sealed class ProcessingStatusRequestHandler([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource)
    : IQueryHandler<ReadProcessingStatusQuery, AppResult<PostProcessingStatusModel>>
{
    /// <inheritdoc />
    public async ValueTask<AppResult<PostProcessingStatusModel>> HandleAsync(ReadProcessingStatusQuery message, CancellationToken ct)
    {
        return AppResult<PostProcessingStatusModel>.Ok(new() { Parked = await PostgresReprocessingRepository.ReadParkedCountsAsync(dataSource, ct) });
    }
}
