using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Queues the extractions a selector's new pairs call for, after it was created or changed.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed class SelectorExtractionHook(
    IServiceProvider services,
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
        if (result is Result<int>.Success { Value: var queued })
            logger.LogInformation("Selector subscription {SubscriptionId} queued {Count} extractions", subscriptionId, queued);
        else
            logger.LogDebug("Selector subscription {SubscriptionId} queued no extractions: {Reason}", subscriptionId, ((Result<int>.Failure)result).Error.Message);
    }
}
