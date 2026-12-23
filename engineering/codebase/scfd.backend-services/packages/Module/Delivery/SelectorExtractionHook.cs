using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Queues the extractions a selector's new pairs call for, after it was created or changed.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed partial class SelectorExtractionHook(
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
            AppErrorType errorType = ((Result<int>.Failure)result).Error.Type;
            LogExtractionsNotQueued(subscriptionId, errorType);
            return;
        }

        LogExtractionsQueued(subscriptionId, queued);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        // A row a worker holds takes a place in the limit but is not queued again, so the count lacks it.
        if (queued + await PostgresSelectorRepository.CountHeldExtractionsAsync(connection, cancellationToken) < BackfillLimit)
            return;

        var wanted = await services.GetRequiredService<PostExtractionGate>().WantedAsync(connection, cancellationToken);
        var (matching, left) = await PostgresSelectorRepository.CountExtractionsAsync(connection, wanted, windowSinceUtc, cancellationToken);
        // The verb takes the newest posts first and counts the queued ones again, so its limit covers them too.
        if (left > 0)
        {
            string sinceArgument = windowSinceUtc is { } since ? $" --since {since.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}" : string.Empty;
            LogPostsLeftUnextracted(subscriptionId, left, sinceArgument, matching);
        }
    }

    [LoggerMessage(EventId = 1703, Level = LogLevel.Debug, Message = "Selector subscription {SubscriptionId} queued no extractions: {ErrorType}")]
    private partial void LogExtractionsNotQueued(Guid subscriptionId, AppErrorType errorType);

    [LoggerMessage(EventId = 1704, Level = LogLevel.Information,
        Message = "Selector subscription {SubscriptionId} queued {ExtractionCount} extractions")]
    private partial void LogExtractionsQueued(Guid subscriptionId, int extractionCount);

    [LoggerMessage(EventId = 1705, Level = LogLevel.Warning, Message = "Selector subscription {SubscriptionId} left {PostCount} "
        + "matching posts without an extraction; queue them with extract backfill{SinceArgument} --limit {Limit}")]
    private partial void LogPostsLeftUnextracted(Guid subscriptionId, long postCount, string sinceArgument, long limit);
}
