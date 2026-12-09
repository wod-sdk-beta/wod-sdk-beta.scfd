using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Appends a post revision to interested subscriptions inside the post writer's transaction.</summary>
internal static class DeliveryEventWriter
{
    /// <summary>Appends a post write to the channel subscriptions that follow it, then to its selector subscriptions.</summary>
    /// <remarks>Every subscriber reads the whole pool: a channel judges and receives the post as stored, and its subscription
    /// filter alone decides its feed. An event names the triggering link and run as the write gave them.</remarks>
    internal static async Task AppendAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, DeliveryEventType type, Guid? runId, Guid? linkId, DateTimeOffset at, DeliveryPostFilters filters, CancellationToken ct)
    {
        var subscriptions = new List<(Guid Id, string? FilterKey, bool WasSeen, string? State, bool IsUnmatched, Guid PostSourceId, PipelineScope Scope, string? Received)>();
        await using (var command = connection.Command(transaction, """
                         SELECT s.id,s.filter_key,previous.id IS NOT NULL,previous.payload->>'status',COALESCE(revision.type='post.unmatched',false),
                             p.post_source_id,p.scope::text,CASE WHEN CAST(@changed AS boolean) THEN previous.payload->>'base' END
                         FROM scfd.subscriptions s JOIN scfd.pipelines p ON p.id=s.pipeline_id
                         LEFT JOIN LATERAL (SELECT e.id,e.payload FROM scfd.subscription_event e
                             WHERE e.subscription_id=s.id AND e.post_id=@post ORDER BY e.id DESC LIMIT 1) previous ON true
                         LEFT JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e
                             WHERE e.subscription_id=s.id AND e.post_id=@post AND e.type IN ('post.new','post.changed','post.extracted','post.unmatched')
                             ORDER BY e.id DESC LIMIT 1) revision ON true
                         WHERE s.status='active' AND (
                             (CAST(@run AS uuid) IS NOT NULL AND p.id=(SELECT pipeline_id FROM scfd.runs WHERE id=@run))
                             OR (CAST(@run AS uuid) IS NULL AND EXISTS(SELECT 1 FROM scfd.post_links l WHERE
                                 (l.post_id=@post OR l.post_id=CAST(@merged AS uuid)) AND l.post_source_id=p.post_source_id AND l.retired_at IS NULL))
                             OR previous.id IS NOT NULL)
                         """, ("run", runId), ("post", post.Id), ("merged", post.MergedInto),
                         ("changed", type == DeliveryEventType.PostChanged)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct)) subscriptions.Add((reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetBoolean(2), reader.IsDBNull(3) ? null : reader.GetString(3), reader.GetBoolean(4), reader.GetGuid(5),
                StoreJson.Read(reader.GetString(6), new PipelineScope()), reader.IsDBNull(7) ? null : reader.GetString(7)));
        var tenant = subscriptions.Count == 0 ? null : post;
        if (tenant is not null)
            foreach (var subscription in subscriptions)
            {
                bool withinSection = !subscription.Scope.IsRestrictedToPath
                    || tenant.Links.Any(link => link.PostSourceId == subscription.PostSourceId && subscription.Scope.HasUrl(link.Url));
                var verdict = withinSection ? filters.IsPassing(subscription.FilterKey, tenant.Base) : false;
                bool isStateUpdated = subscription.State != post.Status.ToString().ToLowerInvariant();

                if (verdict == true && !isStateUpdated && !subscription.IsUnmatched && subscription.Received is { } received
                    && filters.ShouldIgnoreTagOnlyUpdate(subscription.FilterKey) && TagOnlyUpdate.Is(received, post.Base))
                    continue;

                if (Deliverable(type, verdict, subscription.WasSeen, subscription.IsUnmatched, isStateUpdated) is { } delivered)
                    await AppendOneAsync(connection, transaction, subscription.Id, tenant, delivered, runId, linkId, "ingest", at, ct);
            }
        await AppendSelectorsAsync(connection, transaction, post, type, runId, linkId, at, ct);
    }

    /// <summary>Appends a done extraction answer to the subscriptions that already hold the post, as <c>post.extracted</c>:
    /// the post's own snapshot at its current revision with the answer added to its <c>base.extras</c>, which the stored post
    /// never holds.</summary>
    /// <remarks>
    ///   - a channel subscription gets it only when it already holds the post (an earlier <c>post.new</c>, <c>post.changed</c> or
    ///     <c>post.extracted</c>) and the post passes its section and filter now; an absent or throwing filter, or a failing
    ///     one, sends nothing, so an answer never raises <c>post.unmatched</c>
    ///   - a selector subscription judges the snapshot as it judges any content write (<see cref="AppendSelectorsAsync"/>)
    ///   - both judge and receive the copy their tenant may see, as <see cref="AppendAsync"/> does
    ///   - the item suffix joins the item hash, so one post revision holds one event per answer: a replay of the same answer
    ///     writes nothing, a re-run by another prompt version or model is a new event
    /// </remarks>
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
        var holders = new List<(Guid Id, string? FilterKey, Guid PostSourceId, PipelineScope Scope)>();
        await using (var command = connection.Command(transaction, """
                         SELECT s.id,s.filter_key,p.post_source_id,p.scope::text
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
                    || tenant.Links.Any(link => link.PostSourceId == holder.PostSourceId && holder.Scope.HasUrl(link.Url));
                if (withinSection && filters.IsPassing(holder.FilterKey, tenant.Base) == true)
                    await AppendOneAsync(connection, transaction, holder.Id, tenant, DeliveryEventType.PostExtracted, null, null, "ingest", at, ct,
                        itemSuffix: itemSuffix);
            }
        await AppendSelectorsAsync(connection, transaction, carrying, DeliveryEventType.PostExtracted, null, null, at, ct, itemSuffix);
    }

    /// <summary>Appends a post write to the container's selector subscriptions: each judges the revision's own envelope
    /// and <see cref="SubscriptionSelectorMatcher.Choose"/> names what its log receives, with the verdict beside it.</summary>
    /// <remarks>A selector subscription follows tags and sources, not one pipeline, so every write reaches
    /// it whatever run caused it. A post the selector cannot judge yet is pending: no event, until the tags' own
    /// <c>post.changed</c> arrives. A selector judges and receives the post as stored; its selector alone decides its feed.</remarks>
    private static async Task AppendSelectorsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, DeliveryEventType type, Guid? runId, Guid? linkId,
        DateTimeOffset at, CancellationToken ct, string? itemSuffix = null)
    {
        var selectors = await PostgresSelectorRepository.ReadSelectorsAsync(connection, transaction, post.Id, ct);

        if (selectors.Count == 0)
            return;

        var scope = await PostgresSelectorRepository.ReadScopeAsync(connection, transaction, selectors.Select(selector => selector.Selector), ct);

        var facts = PostgresSelectorRepository.Facts(post, scope.PostPublishers);
        string state = post.Status.ToString().ToLowerInvariant();
        foreach (var selector in selectors)
        {
            var evaluation = SubscriptionSelectorMatcher.Evaluate(selector.Selector, facts, scope.Sections, selector.Schema, selector.Context);
            if (SubscriptionSelectorMatcher.Choose(type, evaluation.VerdictType, selector.WasSeen, selector.IsUnmatched, selector.State != state) is { } delivered)
                await AppendOneAsync(connection, transaction, selector.Id, post, delivered, runId, linkId, "ingest", at, ct,
                    PostgresSelectorRepository.Matched(selector.Version, evaluation), itemSuffix);
        }
    }

    /// <summary>Chooses what one subscription receives for a post write, or null for nothing.</summary>
    /// <param name="type">The write's own type.</param>
    /// <param name="verdict">Whether the revision passes the subscription's section and filter; null when an absent or
    /// throwing filter cannot judge it.</param>
    /// <param name="wasSeen">Whether the subscription already holds the post.</param>
    /// <param name="isUnmatched">Whether the subscription's newest revision record for the post is <c>post.unmatched</c>.</param>
    /// <param name="isStateUpdated">Whether the post's state differs from the subscription's newest record.</param>
    /// <remarks>A passing revision always goes out. A held post keeps its lifecycle events. Its first revision that
    /// fails goes out once as <c>post.unmatched</c>; later failing revisions are withheld, a restore from gone included,
    /// until one passes again as its own type. An undecided filter neither unmatches nor admits, but keeps a held post's
    /// state changes.</remarks>
    internal static DeliveryEventType? Deliverable(DeliveryEventType type, bool? verdict, bool wasSeen, bool isUnmatched, bool isStateUpdated) =>
        verdict == true ? type
        : !wasSeen ? null
        : DeliveryPostFilters.IsLifecycle(type) ? type
        : isUnmatched ? null
        : verdict == false ? DeliveryEventType.PostUnmatched
        : isStateUpdated ? type
        : null;

    /// <summary>Holds how many posts a subscription's backfill reads and writes at once.</summary>
    internal const int BackfillChunkSize = 200;

    /// <summary>Holds the insert every delivery write reaches, for one event; a repeat of the same item and type writes nothing.</summary>
    private const string InsertEventSql = $"""
        INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,post_id,post_key,revision,link_id,run_id,reason,occurred_at,payload,matched)
        SELECT @subscription,@event,@item,@type,@post,@key,@revision,@link,@run,@reason,@at,CAST(@payload AS jsonb),CAST(@matched AS jsonb)
        WHERE NOT {CatalogGate.PostOff}
        ON CONFLICT(subscription_id,item_id,type) DO NOTHING
        """;

    /// <summary>Appends one event of a post revision to a subscription's log; a repeat of the same item and type writes nothing.</summary>
    /// <remarks>It writes nothing, an unmatch included, for a post whose every link is a source the instance turned off in its
    /// source catalog: this is the one insert every delivery write reaches, ingest, extraction, backfill, selector change and adopt.
    /// A selector subscription's event carries its verdict json (<see cref="PostgresSelectorRepository.Matched"/>) in <c>matched</c>.
    /// The payload is written as given. An item suffix such as <c>:s2</c>, a selector change's
    /// version, joins the item hash input so a second unmatch or re-match at the same revision stays a distinct item.</remarks>
    internal static Task<int> AppendOneAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid subscriptionId, PostModel post, DeliveryEventType type, Guid? runId, Guid? linkId, string reason, DateTimeOffset at, CancellationToken ct,
        string? matched = null, string? itemSuffix = null) =>
        connection.ExecuteAsync(transaction, InsertEventSql, ct, EventValues(subscriptionId, post, type, runId, linkId, reason, at, matched, itemSuffix));

    /// <summary>Appends a chunk of backfill events to a subscription's log in one round trip, in the order given.</summary>
    /// <param name="connection">The connection that runs the batch.</param>
    /// <param name="transaction">The transaction the batch joins.</param>
    /// <param name="subscriptionId">The subscription the events belong to.</param>
    /// <param name="events">The events, in the order they enter the log.</param>
    /// <param name="at">The time the events are stamped with.</param>
    /// <param name="ct">Cancels the batch.</param>
    /// <returns>The number of events written; a repeated item, or a post the catalog turned off, writes none.</returns>
    /// <remarks>Each event is the statement <see cref="AppendOneAsync"/> runs, with its own gate and its own conflict rule, and the
    /// batch runs them one after another, so the rows get their log ids in the order given.</remarks>
    internal static async Task<int> AppendBackfillAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid subscriptionId,
        IReadOnlyList<DeliveryBackfillEvent> events, DateTimeOffset at, CancellationToken ct)
    {
        if (events.Count == 0) return 0;

        await using var batch = new NpgsqlBatch(connection, transaction);
        foreach (var item in events)
        {
            var command = new NpgsqlBatchCommand(InsertEventSql);
            foreach (var (name, value) in EventValues(subscriptionId, item.Post, DeliveryEventType.PostNew, null, null, "backfill", at, item.Matched, null))
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            batch.BatchCommands.Add(command);
        }

        return await batch.ExecuteNonQueryAsync(ct);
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
