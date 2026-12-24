using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Drives Layer 2 extraction demand: the configured pairs plus one pair per selector domain include.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
public sealed class SelectorPostExtractionDemand(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IOptionsMonitor<PostExtractionOptions> options,
    IUtcClock clock) : IPostExtractionDemand
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromSeconds(10);

    private readonly object gate = new();
    private Snapshot? snapshot;
    private int generation;

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken cancellationToken = default) =>
        WantedAsync(null, cancellationToken);

    /// <summary>Lists the pairs wanted now, reading over <paramref name="connection"/> when the caller holds one.</summary>
    internal async ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(NpgsqlConnection? connection, CancellationToken ct)
    {
        var selectorPairs = await SelectorPairsAsync(connection, ct);

        return PostExtractionDemand.Normalize([.. options.CurrentValue.Wanted, .. selectorPairs]);
    }

    /// <summary>Forgets the cached selector pairs, so the next call reads the active selectors again.</summary>
    public void Invalidate()
    {
        lock (gate)
        {
            generation++;
            snapshot = null;
        }
    }

    private async ValueTask<IReadOnlyList<PostExtractionWant>> SelectorPairsAsync(NpgsqlConnection? connection, CancellationToken ct)
    {
        int seen;

        lock (gate)
        {
            if (snapshot is { } cached && clock.UtcNow < cached.ExpiresAt)
                return cached.Pairs;

            seen = generation;
        }

        var pairs = new List<PostExtractionWant>();
        const string sql = "SELECT selector::text FROM scfd.subscriptions WHERE type='selector' AND status='active' ORDER BY created_at,id";
        await using (var command = connection?.Command(null, sql) ?? dataSource.CreateCommand(sql))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
            {
                foreach (var (subjectType, domain) in SelectorRules.Pairs(PostgresSelectorRepository.ReadSelector(reader.GetString(0))))
                    pairs.Add(new PostExtractionWant { SubjectType = subjectType, Domain = domain });
            }
        var read = (IReadOnlyList<PostExtractionWant>)[.. pairs.Distinct()];

        lock (gate)
        {
            // A change that landed while the read ran leaves the cache empty: this answer may predate it.
            if (generation == seen)
                snapshot = new Snapshot(read, clock.UtcNow.Add(CacheFor));
        }

        return read;
    }

    private sealed record Snapshot(IReadOnlyList<PostExtractionWant> Pairs, DateTimeOffset ExpiresAt);
}
