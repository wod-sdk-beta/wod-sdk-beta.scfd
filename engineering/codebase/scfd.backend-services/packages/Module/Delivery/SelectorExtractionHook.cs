using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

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

    /// <summary>Holds how far back a post write may be stamped that commits after the read before the lock.</summary>
    /// <remarks>Covers the write's own time under the posts lock and the difference between the hosts' clocks.</remarks>
    private static readonly TimeSpan MovedMargin = TimeSpan.FromMinutes(10);

    private bool IsExtracting => services.GetService<IPostExtractionBroker>() is not null && services.GetRequiredService<PostExtractionGate>().IsEnabled;

    /// <inheritdoc />
    public async Task<SelectorUpdateWrite> OnPreparingAsync(NpgsqlConnection connection, Guid? subscriptionId, SubscriptionSelector selector,
        DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
    {
        if (!IsExtracting || services.GetService<IPostExtractionDemand>() is not SelectorPostExtractionDemand demand)
            return static (_, _) => Task.CompletedTask;

        // The read of every tagged post runs before the posts lock; under it only the posts found and those moved since are read.
        var movedSince = clock.UtcNow - MovedMargin;
        var expected = await demand.ReadWantedAsync(connection, subscriptionId, selector, cancellationToken);
        var found = await PostgresPostExtractionRepository.FindMissingAsync(connection, expected, windowSinceUtc, BackfillLimit, cancellationToken);

        return async (transaction, ct) =>
        {
            // The hosts' pairs lack a change that is not committed, so they are read in its transaction.
            var wanted = await demand.ReadWantedAsync(connection, transaction, ct);
            // A pair another change brought meanwhile was not looked for, so every post is read again.
            var candidates = wanted.All(expected.Contains) ? new ExtractionCandidates([.. found.Select(work => work.PostId)], movedSince) : null;
            var now = clock.UtcNow;
            await PostgresSelectorRepository.QueueExtractionsAsync(connection, transaction, wanted, candidates, windowSinceUtc, BackfillLimit, now, DueAt(now), ct);
        };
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
        var missing = await PostgresPostExtractionRepository.FindMissingAsync(connection, wanted, windowSinceUtc, BackfillLimit, cancellationToken);
        var now = clock.UtcNow;
        await PostgresPostWorkRepository.QueueMissingAsync(connection, missing, isRestart: false, now, DueAt(now), cancellationToken);
        LogExtractionsQueued(subscriptionId, missing.Count);

        if (missing.Count < BackfillLimit)
            return;

        var (matching, left) = await PostgresSelectorRepository.CountExtractionsAsync(connection, wanted, windowSinceUtc, cancellationToken);
        // The verb takes the newest posts first and counts the queued ones again, so its limit covers them too.
        if (left > 0)
        {
            string sinceArgument = windowSinceUtc is { } since
                ? string.Create(CultureInfo.InvariantCulture, $" --since {since.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}") : string.Empty;
            LogPostsLeftUnextracted(subscriptionId, left, sinceArgument, matching);
        }
    }

    /// <summary>Returns when a queued extraction is due: once no host can hold older pairs.</summary>
    /// <remarks>A worker removes a claimed row that its cached pairs do not want.</remarks>
    private static DateTimeOffset DueAt(DateTimeOffset now) => now + 2 * SelectorPostExtractionDemand.CacheFor;

    [LoggerMessage(EventId = 1704, Level = LogLevel.Information,
        Message = "Selector subscription {SubscriptionId} queued {ExtractionCount} extractions")]
    private partial void LogExtractionsQueued(Guid subscriptionId, long extractionCount);

    [LoggerMessage(EventId = 1705, Level = LogLevel.Warning, Message = "Selector subscription {SubscriptionId} left {PostCount} "
        + "matching posts without an extraction; queue them with extract backfill{SinceArgument} --limit {Limit}")]
    private partial void LogPostsLeftUnextracted(Guid subscriptionId, long postCount, string sinceArgument, long limit);
}
