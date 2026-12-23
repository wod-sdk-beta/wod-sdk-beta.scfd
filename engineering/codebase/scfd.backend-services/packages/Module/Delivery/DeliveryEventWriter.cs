using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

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
    /// <param name="connection">The connection the write runs on.</param>
    /// <param name="transaction">The post write's transaction.</param>
    /// <param name="post">The post after the write.</param>
    /// <param name="before">The post's status before the write.</param>
    /// <param name="type">The write's own type.</param>
    /// <param name="runId">The run that caused the write, or null.</param>
    /// <param name="linkId">The link that caused the write, or null.</param>
    /// <param name="at">The write's time.</param>
    /// <param name="filters">The host's post filters.</param>
    /// <param name="foundBy">The pipelines that found the post with this write.</param>
    /// <param name="ct">Cancels the write.</param>
    internal static async Task AppendAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, PostStatus? before, DeliveryEventType type,
        Guid? runId, Guid? linkId, DateTimeOffset at, DeliveryPostFilters filters, IReadOnlyCollection<Guid> foundBy, CancellationToken ct)
    {
        bool isReturning = ChannelDeliveryRules.IsReturning(before, StatusOf(post));
        var joined = new List<ChannelSubscription>();
        foreach (var subscription in await ReadChannelsAsync(connection, transaction, post, null, type == DeliveryEventType.PostChanged, ct))
        {
            var verdict = IsWithinSection(subscription, post) ? filters.IsPassing(subscription.FilterKey, post.Base) : false;
            bool isStateUpdated = subscription.State != post.Status.ToString().ToLowerInvariant();

            if (verdict == true && !isStateUpdated && !subscription.IsUnmatched && subscription.Received is { } received
                && filters.ShouldIgnoreTagOnlyUpdate(subscription.FilterKey) && IsTagOnlyUpdate(received, post))
                continue;

            if (ChannelDeliveryRules.Choose(type, verdict, subscription.WasSeen, subscription.IsUnmatched, isStateUpdated, StatusOf(post),
                    isReturning || foundBy.Contains(subscription.PipelineId)) is not { } delivered)
                continue;

            await AppendOneAsync(connection, transaction, subscription.Id, post, delivered, runId, linkId, "ingest", at, ct);
            if (!subscription.WasSeen && type != DeliveryEventType.PostNew)
                joined.Add(subscription);
        }
        await AppendStoredAnswerAsync(connection, transaction, post, joined, at, filters, ct);
        await AppendSelectorsAsync(connection, transaction, post, type, isReturning, runId, linkId, at, ct);
    }

    /// <summary>Appends an unchanged post as <c>post.new</c> to the pipelines that found it only now.</summary>
    /// <remarks>A gone post sends nothing; it reaches them when it comes back.</remarks>
    internal static async Task AppendFoundAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, IReadOnlyCollection<Guid> foundBy,
        Guid? runId, Guid? linkId, DateTimeOffset at, DeliveryPostFilters filters, CancellationToken ct)
    {
        if (foundBy.Count == 0 || post.MergedInto is not null || post.Status is not (PostStatus.Live or PostStatus.Suspect)) return;

        var joined = new List<ChannelSubscription>();
        foreach (var subscription in await ReadChannelsAsync(connection, transaction, post, foundBy, false, ct))
            if (!subscription.WasSeen && IsWithinSection(subscription, post) && filters.IsPassing(subscription.FilterKey, post.Base) == true)
            {
                await AppendOneAsync(connection, transaction, subscription.Id, post, DeliveryEventType.PostNew, runId, linkId, "ingest", at, ct);
                joined.Add(subscription);
            }
        await AppendStoredAnswerAsync(connection, transaction, post, joined, at, filters, ct);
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

    private static bool IsWithinSection(ChannelSubscription subscription, PostModel post) => IsWithinSection(subscription.ContentSourceId, subscription.Scope, post);

    /// <summary>Tells whether one of the post's live links lies in a pipeline's section of its source.</summary>
    internal static bool IsWithinSection(Guid contentSourceId, PipelineScope scope, PostModel post) => !scope.IsRestrictedToPath
        || post.Links.Any(link => link.ContentSourceId == contentSourceId && scope.HasUrl(link.Url));

    private static bool IsTagOnlyUpdate(string received, PostModel post) =>
        ChannelDeliveryRules.IsTagOnlyUpdate(JsonNode.Parse(received), JsonNode.Parse(StoreJson.Write(post.Base)));

    /// <summary>Returns the post's status, or null when it is merged into another post.</summary>
    private static PostStatus? StatusOf(PostModel post) => post.MergedInto is null ? post.Status : null;

    /// <summary>Appends a done extraction answer to the holders of the post as <c>post.extracted</c>.</summary>
    internal static async Task AppendExtractedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, string extrasKey,
        JsonElement extras, string itemSuffix, DateTimeOffset at, DeliveryPostFilters filters, CancellationToken ct)
    {
        var carrying = WithExtras(post, extrasKey, extras);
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
        foreach (var holder in holders)
            if (IsWithinSection(holder.ContentSourceId, holder.Scope, carrying) && filters.IsPassing(holder.FilterKey, carrying.Base) == true)
                await AppendOneAsync(connection, transaction, holder.Id, carrying, DeliveryEventType.PostExtracted, null, null, "ingest", at, ct,
                    itemSuffix: itemSuffix);
        await AppendSelectorsAsync(connection, transaction, carrying, DeliveryEventType.PostExtracted, isReturning: false, null, null, at, ct, itemSuffix);
    }

    /// <summary>Appends the post's stored listing answer to subscriptions that got the post only now.</summary>
    private static async Task AppendStoredAnswerAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post,
        IReadOnlyList<ChannelSubscription> joined, DateTimeOffset at, DeliveryPostFilters filters, CancellationToken ct)
    {
        if (joined.Count == 0 || await ReadStoredAnswerAsync(connection, transaction, post, ct) is not { } answer) return;

        var carrying = WithExtras(post, ListingAiExtras.Key, ListingAiExtras.Build(answer));
        // An answer about an earlier revision is its own item, or the next answer about this one would count as its repeat.
        string itemSuffix = ListingAiExtras.ItemSuffix(answer) + (answer.Revision == post.Revision ? string.Empty : $":r{answer.Revision}");
        foreach (var subscription in joined.Where(subscription => filters.IsPassing(subscription.FilterKey, carrying.Base) == true))
            await AppendOneAsync(connection, transaction, subscription.Id, carrying, DeliveryEventType.PostExtracted, null, null, "ingest", at, ct,
                itemSuffix: itemSuffix);
    }

    /// <summary>Reads the done listing answer about the post's current title and text, or null when there is none.</summary>
    private static async Task<PostExtractionRecord?> ReadStoredAnswerAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, CancellationToken ct)
    {
        var contentHash = PostTagsContent.Hash(post.Base);
        await using var command = connection.Command(transaction, """
            SELECT revision,prompt_version,model,role,answer::text,flags::text FROM scfd.post_extractions
            WHERE post_id=@post AND content_hash=@hash AND use_case=@useCase AND status='done'
            """, ("post", post.Id), ("hash", contentHash), ("useCase", PostExtractionConstants.ListingUseCase));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct)) return null;

        return new PostExtractionRecord(post.Id, contentHash, PostExtractionConstants.ListingUseCase, reader.GetInt32(0), ExtractionStatus.Done,
            Error: null, reader.IsDBNull(1) ? null : reader.GetInt32(1), PromptHash: null, InferenceId: null, reader.IsDBNull(2) ? null : reader.GetString(2),
            new ValidatedExtraction(JsonElement.Parse(reader.GetString(4)), reader.GetString(3), PostgresPostTagsRepository.Read(reader.GetString(5), new List<PostTagsFlag>())),
            Attempts: 1, RetryAtUtc: null, Claim: null, CostMicroUsd: 0);
    }

    private static PostModel WithExtras(PostModel post, string key, JsonElement extras) =>
        post with { Base = post.Base with { Extras = new Dictionary<string, JsonElement>(post.Base.Extras) { [key] = extras } } };

    /// <summary>Appends a post write to the container's selector subscriptions, each judging the revision.</summary>
    /// <remarks>Every write reaches a selector; a post it cannot judge yet gets no event.</remarks>
    private static async Task AppendSelectorsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostModel post, DeliveryEventType type, bool isReturning,
        Guid? runId, Guid? linkId, DateTimeOffset at, CancellationToken ct, string? itemSuffix = null)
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
            if (SubscriptionSelectorMatcher.Choose(type, evaluation.VerdictType, selector.WasSeen, selector.IsUnmatched, selector.State != state, StatusOf(post), isReturning) is { } delivered)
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
