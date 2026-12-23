using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents an active channel subscription, with what its log holds of one post.</summary>
/// <param name="Id">The subscription's identifier.</param>
/// <param name="PipelineId">The pipeline it follows.</param>
/// <param name="FilterKey">Its post filter, or null.</param>
/// <param name="WasSeen">Whether the log holds any event of the post.</param>
/// <param name="State">The post state the log's newest event of the post carried, or null when none.</param>
/// <param name="IsUnmatched">Whether the log's newest content event of the post is <c>post.unmatched</c>.</param>
/// <param name="ContentSourceId">The pipeline's source.</param>
/// <param name="Scope">The pipeline's section.</param>
/// <param name="Received">The envelope of the newest event, read for a <c>post.changed</c> only.</param>
internal sealed record ChannelSubscription(Guid Id, Guid PipelineId, string? FilterKey, bool WasSeen, string? State, bool IsUnmatched,
    Guid ContentSourceId, PipelineScope Scope, string? Received);

/// <summary>Appends a post revision to interested subscriptions inside the post writer's transaction.</summary>
/// <remarks>Described in <c>packages/Module/Delivery/delivery.md</c>.</remarks>
internal static class DeliveryEventWriter
{
    /// <summary>Appends a post write to the channel subscriptions that follow it, then to its selectors.</summary>
    /// <remarks>A pipeline in <paramref name="foundBy"/> found the post with this write: <c>post.new</c> to it.</remarks>
    internal static async Task AppendAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, DeliveryEventType type, Guid? runId, Guid? linkId, DateTimeOffset at, DeliveryPostFilters filters, CancellationToken ct, IReadOnlyCollection<Guid>? foundBy = null)
    {
        foreach (var subscription in await ReadChannelsAsync(connection, transaction, post, null, type == DeliveryEventType.PostChanged, ct))
        {
            var verdict = IsWithinSection(subscription, post) ? filters.IsPassing(subscription.FilterKey, post.Base) : false;
            bool isStateUpdated = subscription.State != post.Status.ToString().ToLowerInvariant();

            if (verdict == true && !isStateUpdated && !subscription.IsUnmatched && subscription.Received is { } received
                && filters.ShouldIgnoreTagOnlyUpdate(subscription.FilterKey) && IsTagOnlyUpdate(received, post))
                continue;

            var written = !subscription.WasSeen && foundBy?.Contains(subscription.PipelineId) is true ? DeliveryEventType.PostNew : type;
            if (ChannelDeliveryRules.Choose(written, verdict, subscription.WasSeen, subscription.IsUnmatched, isStateUpdated, IsLive(post)) is { } delivered)
                await AppendOneAsync(connection, transaction, subscription.Id, post, delivered, runId, linkId, "ingest", at, ct);
        }
        await AppendSelectorsAsync(connection, transaction, post, type, runId, linkId, at, ct);
    }

    /// <summary>Appends an unchanged post as <c>post.new</c> to the pipelines that found it only now.</summary>
    /// <remarks>A gone post sends nothing; it reaches them when it comes back.</remarks>
    internal static async Task AppendFoundAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, IReadOnlyCollection<Guid> foundBy,
        Guid? runId, Guid? linkId, DateTimeOffset at, DeliveryPostFilters filters, CancellationToken ct)
    {
        if (foundBy.Count == 0 || post.MergedInto is not null || post.Status is not (PostStatus.Live or PostStatus.Suspect)) return;

        foreach (var subscription in await ReadChannelsAsync(connection, transaction, post, foundBy, false, ct))
            if (!subscription.WasSeen && IsWithinSection(subscription, post) && filters.IsPassing(subscription.FilterKey, post.Base) == true)
                await AppendOneAsync(connection, transaction, subscription.Id, post, DeliveryEventType.PostNew, runId, linkId, "ingest", at, ct);
    }

    /// <summary>Reads the channel subscriptions that hold the post or whose pipeline found it.</summary>
    /// <param name="connection">The connection the read runs on.</param>
    /// <param name="transaction">The transaction the read joins.</param>
    /// <param name="post">The post.</param>
    /// <param name="pipelines">The pipelines to read the subscriptions of, or null for all.</param>
    /// <param name="shouldReadReceived">Whether to read the envelope each subscription last received.</param>
    /// <param name="ct">Cancels the read.</param>
    private static async Task<List<ChannelSubscription>> ReadChannelsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post,
        IReadOnlyCollection<Guid>? pipelines, bool shouldReadReceived, CancellationToken ct)
    {
        var subscriptions = new List<ChannelSubscription>();
        await using var command = connection.Command(transaction, """
            SELECT s.id,p.id,s.filter_key,previous.id IS NOT NULL,previous.payload->>'status',COALESCE(revision.type='post.unmatched',false),
                p.content_source_id,p.scope::text,CASE WHEN CAST(@received AS boolean) THEN previous.payload->>'base' END
            FROM scfd.subscriptions s JOIN scfd.pipelines p ON p.id=s.pipeline_id
            LEFT JOIN LATERAL (SELECT e.id,e.payload FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id AND e.post_id=@post ORDER BY e.id DESC LIMIT 1) previous ON true
            LEFT JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id AND e.post_id=@post AND e.type IN ('post.new','post.changed','post.extracted','post.unmatched')
                ORDER BY e.id DESC LIMIT 1) revision ON true
            WHERE s.status='active' AND (CAST(@pipelines AS uuid[]) IS NULL OR p.id=ANY(CAST(@pipelines AS uuid[])))
              AND (previous.id IS NOT NULL OR EXISTS(SELECT 1 FROM scfd.post_links l JOIN scfd.post_link_pipelines f ON f.link_id=l.id
                  WHERE l.post_id=@post AND l.retired_at IS NULL AND f.pipeline_id=p.id))
            """, ("post", post.Id), ("received", shouldReadReceived), ("pipelines", pipelines?.ToArray()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            subscriptions.Add(new ChannelSubscription(reader.GetGuid(0), reader.GetGuid(1), reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetBoolean(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetBoolean(5), reader.GetGuid(6),
                StoreJson.Read(reader.GetString(7), new PipelineScope()), reader.IsDBNull(8) ? null : reader.GetString(8)));

        return subscriptions;
    }

    private static bool IsWithinSection(ChannelSubscription subscription, PostModel post) => !subscription.Scope.IsRestrictedToPath
        || post.Links.Any(link => link.ContentSourceId == subscription.ContentSourceId && subscription.Scope.HasUrl(link.Url));

    private static bool IsTagOnlyUpdate(string received, PostModel post) =>
        ChannelDeliveryRules.IsTagOnlyUpdate(JsonNode.Parse(received), JsonNode.Parse(StoreJson.Write(post.Base)));

    private static bool IsLive(PostModel post) => post.Status == PostStatus.Live && post.MergedInto is null;

    /// <summary>Appends a done extraction answer to the holders of the post as <c>post.extracted</c>.</summary>
    internal static async Task AppendExtractedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, string extrasKey,
        JsonElement extras, string itemSuffix, DateTimeOffset at, DeliveryPostFilters filters, CancellationToken ct)
    {
        var carrying = post with
        {
            Base = post.Base with
            {
                Extras = new Dictionary<string, JsonElement>(post.Base.Extras) { [extrasKey] = extras },
            },
        };
        var holders = new List<(Guid Id, string? FilterKey, Guid ContentSourceId, PipelineScope Scope)>();
        await using (var command = connection.Command(transaction, """
                         SELECT s.id,s.filter_key,p.content_source_id,p.scope::text
                         FROM scfd.subscriptions s JOIN scfd.pipelines p ON p.id=s.pipeline_id
                         WHERE s.status='active' AND EXISTS(
                             SELECT 1 FROM scfd.subscription_event e WHERE e.subscription_id=s.id AND e.post_id=@post
                                 AND e.type IN ('post.new','post.changed','post.extracted'))
                         ORDER BY s.created_at,s.id
                         """, ("post", post.Id)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) holders.Add((reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetGuid(2), StoreJson.Read(reader.GetString(3), new PipelineScope())));
        var tenant = holders.Count == 0 ? null : carrying;
        if (tenant is not null)
            foreach (var holder in holders)
            {
                bool withinSection = !holder.Scope.IsRestrictedToPath
                    || tenant.Links.Any(link => link.ContentSourceId == holder.ContentSourceId && holder.Scope.HasUrl(link.Url));
                if (withinSection && filters.IsPassing(holder.FilterKey, tenant.Base) == true)
                    await AppendOneAsync(connection, transaction, holder.Id, tenant, DeliveryEventType.PostExtracted, null, null, "ingest", at, ct,
                        itemSuffix: itemSuffix);
            }
        await AppendSelectorsAsync(connection, transaction, carrying, DeliveryEventType.PostExtracted, null, null, at, ct, itemSuffix);
    }

    /// <summary>Appends a post write to the container's selector subscriptions, each judging the revision.</summary>
    /// <remarks>Every write reaches a selector; a post it cannot judge yet gets no event.</remarks>
    private static async Task AppendSelectorsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, DeliveryEventType type, Guid? runId, Guid? linkId,
        DateTimeOffset at, CancellationToken ct, string? itemSuffix = null)
    {
        var selectors = await PostgresSelectorRepository.ReadSelectorsAsync(connection, transaction, post.Id, ct);

        if (selectors.Count == 0)
            return;

        var scope = await PostgresSelectorRepository.ReadScopeAsync(connection, transaction, selectors.Select(selector => selector.Selector), ct);

        var facts = PostgresSelectorRepository.Facts(post, scope.ContentPublishers);
        string state = post.Status.ToString().ToLowerInvariant();
        foreach (var selector in selectors)
        {
            var evaluation = SubscriptionSelectorMatcher.Evaluate(selector.Selector, facts, scope.Sections, selector.Schema, selector.Context);
            if (SubscriptionSelectorMatcher.Choose(type, evaluation.VerdictType, selector.WasSeen, selector.IsUnmatched, selector.State != state, IsLive(post)) is { } delivered)
                await AppendOneAsync(connection, transaction, selector.Id, post, delivered, runId, linkId, "ingest", at, ct,
                    PostgresSelectorRepository.Matched(selector.Version, evaluation), itemSuffix);
        }
    }

    /// <summary>Holds how many posts a write that covers many of them reads and writes at once.</summary>
    internal const int BackfillChunkSize = 200;

    /// <summary>Holds the insert every delivery write reaches; a repeated item and type writes nothing.</summary>
    private const string InsertEventSql = $"""
        INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,post_id,post_key,revision,link_id,run_id,reason,occurred_at,payload,matched)
        SELECT @subscription,@event,@item,@type,@post,@key,@revision,@link,@run,@reason,@at,CAST(@payload AS jsonb),CAST(@matched AS jsonb)
        WHERE NOT {CatalogGate.PostOff}
        ON CONFLICT(subscription_id,item_id,type) DO NOTHING
        """;

    /// <summary>Appends one event of a post revision to a subscription's log; a repeat writes nothing.</summary>
    /// <remarks>A post whose every link is a source the catalog turned off gets nothing, an unmatch included.</remarks>
    internal static Task<int> AppendOneAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid subscriptionId, PostModel post, DeliveryEventType type, Guid? runId, Guid? linkId, string reason, DateTimeOffset at, CancellationToken ct,
        string? matched = null, string? itemSuffix = null) =>
        connection.ExecuteAsync(transaction, InsertEventSql, ct, EventValues(subscriptionId, post, type, runId, linkId, reason, at, matched, itemSuffix));

    /// <summary>Appends a chunk of events of stored posts to a subscription's log in one round trip, in order.</summary>
    /// <param name="connection">The connection that runs the batch.</param>
    /// <param name="transaction">The transaction the batch joins.</param>
    /// <param name="subscriptionId">The subscription the events belong to.</param>
    /// <param name="events">The events, in the order they enter the log.</param>
    /// <param name="at">The time the events are stamped with.</param>
    /// <param name="ct">Cancels the batch.</param>
    /// <returns>The events written of each type; a repeated item, or a post the catalog turned off, writes none.</returns>
    /// <remarks>Each event runs <see cref="AppendOneAsync"/> one after another, in the order given.</remarks>
    internal static async Task<IReadOnlyDictionary<DeliveryEventType, int>> AppendRangeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid subscriptionId, IReadOnlyList<DeliveryBackfillEvent> events, DateTimeOffset at, CancellationToken ct)
    {
        var written = new Dictionary<DeliveryEventType, int>();

        if (events.Count == 0) return written;

        await using var batch = new NpgsqlBatch(connection, transaction);
        foreach (var item in events)
        {
            var command = new NpgsqlBatchCommand(InsertEventSql);
            foreach (var (name, value) in EventValues(subscriptionId, item.Post, item.Type, null, null, item.Reason, at, item.Matched, item.ItemSuffix))
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            batch.BatchCommands.Add(command);
        }
        await batch.ExecuteNonQueryAsync(ct);
        for (var index = 0; index < events.Count; index++)
            written[events[index].Type] = written.GetValueOrDefault(events[index].Type) + batch.BatchCommands[index].RecordsAffected;

        return written;
    }

    private static (string Name, object? Value)[] EventValues(Guid subscriptionId, PostModel post, DeliveryEventType type, Guid? runId, Guid? linkId,
        string reason, DateTimeOffset at, string? matched, string? itemSuffix) =>
    [
        ("subscription", subscriptionId), ("event", Guid.CreateVersion7(at)),
        ("item", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{post.Id:N}:{post.Revision}:{type.ToText()}{itemSuffix}"))).ToLowerInvariant()),
        ("type", type.ToText()), ("post", post.Id), ("key", post.Id.ToString("N")), ("revision", post.Revision), ("link", linkId),
        ("run", runId), ("reason", reason), ("at", at), ("payload", StoreJson.Write(post)), ("matched", matched),
    ];
}
