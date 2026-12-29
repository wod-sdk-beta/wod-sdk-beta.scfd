using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Drives Layer 2 extraction demand: the configured pairs plus one pair per selector domain include.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
public sealed class SelectorPostExtractionDemand(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IOptionsMonitor<PostExtractionOptions> options,
    IUtcClock clock) : IPostExtractionDemand
{
    /// <summary>The longest a host may go on using the pairs of selectors that changed since.</summary>
    internal static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(10);

    private readonly object gate = new();
    private Snapshot? snapshot;
    private int generation;

    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken cancellationToken = default)
    {
        var selectorPairs = await SelectorPairsAsync(cancellationToken);

        return PostExtractionDemand.Normalize([.. options.CurrentValue.Wanted, .. selectorPairs]);
    }

    /// <summary>Lists the pairs of the selectors as the caller's transaction sees them, past the cache.</summary>
    /// <remarks>What queues or removes a row asks here: nothing looks again for a post that older pairs left out.</remarks>
    internal async Task<IReadOnlyList<PostExtractionWant>> ReadWantedAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, CancellationToken ct) =>
        PostExtractionDemand.Normalize([.. options.CurrentValue.Wanted,
            .. DistinctPairs(await PostgresSelectorRepository.ReadActiveAsync(connection, transaction, ct))]);

    /// <summary>Lists the pairs that will be wanted once a subscription holds a selector that is not stored yet.</summary>
    /// <param name="connection">The connection the read runs on.</param>
    /// <param name="subscriptionId">The subscription whose stored selector goes, or null for a new one.</param>
    /// <param name="selector">The selector it will hold.</param>
    /// <param name="ct">Cancels the read.</param>
    internal async Task<IReadOnlyList<PostExtractionWant>> ReadWantedAsync(NpgsqlConnection connection, Guid? subscriptionId, SubscriptionSelector selector,
        CancellationToken ct) =>
        PostExtractionDemand.Normalize([.. options.CurrentValue.Wanted,
            .. DistinctPairs(await PostgresSelectorRepository.ReadActiveExceptAsync(connection, subscriptionId, ct)), .. PairsOf(selector)]);

    /// <summary>Forgets the cached selector pairs, so the next call reads the active selectors again.</summary>
    public void Invalidate()
    {
        lock (gate)
        {
            generation++;
            snapshot = null;
        }
    }

    private async ValueTask<IReadOnlyList<PostExtractionWant>> SelectorPairsAsync(CancellationToken ct)
    {
        int seen;

        lock (gate)
        {
            if (snapshot is { } cached && clock.UtcNow < cached.ExpiresAt)
                return cached.Pairs;

            seen = generation;
        }

        var read = DistinctPairs(await PostgresSelectorRepository.ReadActiveAsync(dataSource, ct));

        lock (gate)
        {
            // A change that landed while the read ran leaves the cache empty: this answer may predate it.
            if (generation == seen)
                snapshot = new Snapshot(read, clock.UtcNow.Add(CacheFor));
        }

        return read;
    }

    private static IReadOnlyList<PostExtractionWant> DistinctPairs(IEnumerable<SubscriptionSelector> selectors) =>
        [.. selectors.SelectMany(PairsOf).Distinct()];

    private static IEnumerable<PostExtractionWant> PairsOf(SubscriptionSelector selector) =>
        SelectorRules.Pairs(selector).Select(pair => new PostExtractionWant { SubjectType = pair.SubjectType, Domain = pair.Domain });

    private sealed record Snapshot(IReadOnlyList<PostExtractionWant> Pairs, DateTimeOffset ExpiresAt);
}
