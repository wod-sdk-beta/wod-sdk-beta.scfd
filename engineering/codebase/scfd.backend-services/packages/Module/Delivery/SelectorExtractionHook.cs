using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Queues the extractions a selector's new pairs call for, after it was created or changed.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed class SelectorExtractionHook(
    IServiceProvider services,
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    ILogger<SelectorExtractionHook> logger) : ISelectorUpdateHook
{
    private const int BackfillLimit = 1000;

    /// <inheritdoc />
    public async Task OnUpdatedAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
    {
        if (services.GetService<IPostExtractionDemand>() is SelectorPostExtractionDemand demand)
            demand.Invalidate();

        if (services.GetService<IPostExtractionBroker>() is not { } broker)
            return;

        var result = await broker.BackfillAsync(new PostExtractionBackfillRequest { SinceUtc = windowSinceUtc, Limit = BackfillLimit }, cancellationToken);
        if (result is not Result<int>.Success { Value: var queued })
        {
            logger.LogDebug("Selector subscription {SubscriptionId} queued no extractions: {Reason}", subscriptionId, ((Result<int>.Failure)result).Error.Message);
            return;
        }

        logger.LogInformation("Selector subscription {SubscriptionId} queued {Count} extractions", subscriptionId, queued);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        // A row a worker holds takes a place in the limit but is not queued again, so the count lacks it.
        if (queued + await PostgresSelectorRepository.CountHeldExtractionsAsync(connection, cancellationToken) < BackfillLimit)
            return;

        var wanted = await services.GetRequiredService<PostExtractionGate>().WantedAsync(cancellationToken);
        var (matching, left) = await PostgresSelectorRepository.CountExtractionsAsync(connection, wanted, windowSinceUtc, cancellationToken);
        // The verb takes the newest posts first and counts the queued ones again, so its limit covers them too.
        if (left > 0)
            logger.LogWarning("Selector subscription {SubscriptionId} left {Left} matching posts without an extraction; queue them with "
                + "extract backfill{Since} --limit {Limit}", subscriptionId, left,
                windowSinceUtc is { } since ? $" --since {since.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}" : string.Empty, matching);
    }
}
