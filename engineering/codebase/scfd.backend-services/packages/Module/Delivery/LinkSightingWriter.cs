using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Records that a pipeline's run listed links the store already holds, and delivers their posts.</summary>
/// <remarks>A capture records its own sighting; this covers the listed links a run does not capture again.</remarks>
internal sealed class LinkSightingWriter(
    IEnumerable<IDeliveryPostFilter> filters,
    ListingFieldMaps listingMaps,
    ILogger<LinkSightingWriter> logger,
    TimeProvider time)
{
    private readonly DeliveryPostFilters postFilters = new(filters, logger, time);

    /// <summary>Records the known links among the details a results page lists for the run's pipeline.</summary>
    internal async Task RecordListedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, FrozenRun frozen, StepItem item,
        IReadOnlyList<StepTarget> targets, DateTimeOffset now, CancellationToken ct)
    {
        if (!PostgresLinkPipelineRepository.IsFinding(frozen.Type)) return;

        var details = frozen.Adapter.Steps.Where(step => step.RoleType == StepRoleType.Detail).Select(step => step.Key).ToHashSet(StringComparer.Ordinal);
        var listed = targets.Where(target => details.Contains(target.StepKey)
            && RunPlanner.IsInScope(target.Target, frozen.ContentSource, frozen.Pipeline.Scope, frozen.Adapter)).ToList();

        if (listed.Count == 0) return;

        var addresses = listed.Select(target => PostgresDiscoveryRepository.Address(target.Target)).ToList();
        var keys = listed.Select(target => StoredText.Clean(target.Discovery?.ExternalKey)).OfType<string>().ToList();
        await RecordAsync(connection, transaction, await PostgresLinkPipelineRepository.ReadListedAsync(connection, transaction, item.ContentSourceId,
            item.PipelineId, [.. keys, .. addresses], [.. addresses.Select(ModulePostBroker.UrlKey)], [.. keys, .. addresses.Select(address => "url:" + PostgresDiscoveryRepository.Key(address))], ct),
            item.RunId, now, ct);
    }

    /// <summary>Records a captured detail for every pipeline whose results page had listed it.</summary>
    internal async Task RecordDetailAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, StepItem item, DateTimeOffset now, CancellationToken ct)
    {
        if (item.Payload is not { } payload || !payload.TryGetProperty("discoveryId", out var discovered) || !discovered.TryGetGuid(out var id)) return;

        await RecordAsync(connection, transaction, await PostgresLinkPipelineRepository.ReadDiscoveredAsync(connection, transaction, id, ct),
            item.RunId, now, ct);
    }

    private async Task RecordAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, IReadOnlyList<LinkPipeline> found, Guid runId,
        DateTimeOffset now, CancellationToken ct)
    {
        if (found.Count == 0) return;

        // The lock comes before the rows: a capture that holds it may be recording the same link.
        await connection.LockPostsAsync(transaction, ct);
        var added = await PostgresLinkPipelineRepository.AddRangeAsync(connection, transaction, found, now, ct);
        foreach (var chunk in added.GroupBy(row => row.PostId, row => row.Found).Chunk(DeliveryEventWriter.BackfillChunkSize))
        {
            var byPost = chunk.ToDictionary(group => group.Key, group => group.ToList());
            foreach (var post in await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, transaction, [.. byPost.Keys], ct))
                await DeliveryEventWriter.AppendFoundAsync(connection, transaction, post, [.. byPost[post.Id].Select(pair => pair.PipelineId).Distinct()],
                    runId, byPost[post.Id][0].LinkId, now, postFilters, ct);
        }
    }
}
