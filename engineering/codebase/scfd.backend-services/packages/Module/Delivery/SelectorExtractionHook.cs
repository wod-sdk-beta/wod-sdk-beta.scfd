using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Queues the extractions a selector's new pairs call for, after it was created or changed.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed partial class SelectorExtractionHook(
    IServiceProvider services,
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IUtcClock clock,
    ILogger<SelectorExtractionHook> logger) : ISelectorUpdateHook
{
    private const int BackfillLimit = 1000;

    private bool IsExtracting => services.GetService<IPostExtractionBroker>() is not null && services.GetRequiredService<PostExtractionGate>().IsEnabled;

    /// <inheritdoc />
    public async Task OnUpdatingAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
    {
        // The hosts' pairs lack a change that is not committed, so they are read in its transaction.
        if (IsExtracting && services.GetService<IPostExtractionDemand>() is SelectorPostExtractionDemand demand)
            await QueueAsync(connection, transaction, await demand.ReadWantedAsync(connection, transaction, cancellationToken), windowSinceUtc, cancellationToken);
    }

    /// <inheritdoc />
    public async Task OnUpdatedAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
    {
        if (services.GetService<IPostExtractionDemand>() is SelectorPostExtractionDemand demand)
            demand.Invalidate();

        if (!IsExtracting)
            return;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var wanted = await services.GetRequiredService<PostExtractionGate>().WantedAsync(connection, cancellationToken);
        // Once more: a post tagged since the commit was judged by the pairs this host had cached.
        long queued = await QueueAsync(connection, null, wanted, windowSinceUtc, cancellationToken);
        LogExtractionsQueued(subscriptionId, queued);

        if (queued < BackfillLimit)
            return;

        var (matching, left) = await PostgresSelectorRepository.CountExtractionsAsync(connection, wanted, windowSinceUtc, cancellationToken);
        // The verb takes the newest posts first and counts the queued ones again, so its limit covers them too.
        if (left > 0)
        {
            string sinceArgument = windowSinceUtc is { } since ? $" --since {since.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}" : string.Empty;
            LogPostsLeftUnextracted(subscriptionId, left, sinceArgument, matching);
        }
    }

    /// <summary>Queues the wanted posts of the window, due once no host can hold older pairs.</summary>
    /// <remarks>A worker removes a claimed row that its cached pairs do not want.</remarks>
    private Task<long> QueueAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, IReadOnlyList<PostExtractionWant> wanted,
        DateTimeOffset? windowSinceUtc, CancellationToken ct)
    {
        var now = clock.UtcNow;

        return PostgresSelectorRepository.QueueExtractionsAsync(connection, transaction, wanted, windowSinceUtc, BackfillLimit, now,
            now + 2 * SelectorPostExtractionDemand.CacheFor, ct);
    }

    [LoggerMessage(EventId = 1704, Level = LogLevel.Information,
        Message = "Selector subscription {SubscriptionId} queued {ExtractionCount} extractions")]
    private partial void LogExtractionsQueued(Guid subscriptionId, long extractionCount);

    [LoggerMessage(EventId = 1705, Level = LogLevel.Warning, Message = "Selector subscription {SubscriptionId} left {PostCount} "
        + "matching posts without an extraction; queue them with extract backfill{SinceArgument} --limit {Limit}")]
    private partial void LogPostsLeftUnextracted(Guid subscriptionId, long postCount, string sinceArgument, long limit);
}
