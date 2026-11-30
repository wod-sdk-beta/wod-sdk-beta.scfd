using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Queues the extractions a selector's new pairs call for, after the selector subscription was created or changed.</summary>
/// <remarks>It refreshes <see cref="SelectorPostExtractionDemand"/> when that is the registered demand, then, when the host
/// composes the module's extraction broker, asks it to queue the stored posts of the container the subscription follows
/// whose done tags match a pair wanted there and have no done answer: the posts since the change's window, or every post
/// for a new subscription. Other containers are never backfilled. A host without extraction leaves the hook idle; a
/// refused backfill is logged and never fails the selector write.</remarks>
internal sealed class SelectorExtractionHook(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IServiceProvider services,
    ILogger<SelectorExtractionHook> logger) : ISelectorChangeHook
{
    private const int BackfillLimit = 1000;

    /// <inheritdoc />
    public async Task OnChangedAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
    {
        if (services.GetService<IPostExtractionDemand>() is SelectorPostExtractionDemand demand)
            demand.Invalidate();

        // Only the module's broker can bound a backfill to one container; any other would queue in every container.
        if (services.GetService<IPostExtractionBroker>() is not PostExtractionBroker broker)
            return;

        await using var command = dataSource.CreateCommand("SELECT container_id FROM scfd.subscriptions WHERE id=@id AND kind='selector'");
        command.Parameters.AddWithValue("id", subscriptionId);
        if (await command.ExecuteScalarAsync(cancellationToken) is not Guid containerId)
            return;

        var result = await broker.BackfillContainerAsync(containerId,
            new PostExtractionBackfillRequest { SinceUtc = windowSinceUtc, Limit = BackfillLimit }, cancellationToken);
        if (result is Result<int>.Success { Value: var queued })
            logger.LogInformation("Selector subscription {SubscriptionId} queued {Count} extractions in its container", subscriptionId, queued);
        else
            logger.LogDebug("Selector subscription {SubscriptionId} queued no extractions: {Reason}", subscriptionId, ((Result<int>.Failure)result).Error.Message);
    }
}
