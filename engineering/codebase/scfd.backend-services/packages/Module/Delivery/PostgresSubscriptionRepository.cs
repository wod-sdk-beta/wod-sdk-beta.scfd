using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;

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
/// <param name="Received">The payload of the newest event, read for a <c>post.changed</c> only.</param>
internal sealed record ChannelSubscription(
    Guid Id,
    Guid PipelineId,
    string? FilterKey,
    bool WasSeen,
    string? State,
    bool IsUnmatched,
    Guid ContentSourceId,
    PipelineScope Scope,
    string? Received);

/// <summary>Accesses subscriptions with their selector versions, event log and tenant.</summary>
internal static class PostgresSubscriptionRepository
{
    /// <summary>The event types that carry a post's content, quoted for an <c>IN</c> list.</summary>
    private const string ContentTypes = "'post.new','post.changed','post.extracted','post.unmatched'";

    /// <summary>The condition, over alias <c>p</c>, that a post a subscription never held may be delivered now.</summary>
    /// <remarks>A suspect post may still be there, and its payload carries the status.</remarks>
    internal const string Deliverable = "p.merged_into IS NULL AND p.purged_at IS NULL AND p.status IN ('live','suspect')";

    /// <summary>The columns <see cref="ReadSubscription"/> reads, from ordinal 0 to 13.</summary>
    internal const string Columns =
        "id,tenant_id,pipeline_id,context::text,schema,backfill_mode_type,status,created_at,filter_key,type,name,selector::text,selector_version,rules::text";

    /// <summary>Holds the insert every delivery write reaches; a repeated item and type writes nothing.</summary>
    private const string InsertEventSql = $"""
        INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,post_id,post_key,revision,link_id,run_id,reason,occurred_at,payload,matched)
        SELECT @subscription,@event,@item,@type,@post,@key,@revision,@link,@run,@reason,@at,CAST(@payload AS jsonb),CAST(@matched AS jsonb)
        WHERE NOT {CatalogGate.PostOff}
        ON CONFLICT(subscription_id,item_id,type) DO NOTHING
        """;

    /// <summary>Reads one subscription without its lag, or null when none has the id.</summary>
    internal static async Task<SubscriptionModel?> ReadAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid id,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"SELECT {Columns} FROM scfd.subscriptions WHERE id=@id", ("id", id));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return !await reader.ReadAsync(ct) ? null : ReadSubscription(reader);
    }

    /// <summary>Reads whether the tenant exists and is active.</summary>
    internal static async Task<bool> IsTenantActiveAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid tenantId,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.tenants WHERE id=@id AND status='active'", ct, ("id", tenantId)) is not null;
    }

    /// <summary>Reads the source and scope of a pipeline, or null when there is no such pipeline.</summary>
    internal static async Task<(Guid ContentSourceId, PipelineScope Scope)?> ReadPipelineSectionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid pipelineId,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, "SELECT content_source_id,scope::text FROM scfd.pipelines WHERE id=@pipeline", ("pipeline", pipelineId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetGuid(0), StoreJson.Read(reader, 1, new PipelineScope())) : null;
    }

    /// <summary>Reads whether the tenant has a subscription of the name that is not archived.</summary>
    internal static async Task<bool> IsNameTakenAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid tenantId,
        string? name,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, "SELECT 1 FROM scfd.subscriptions WHERE tenant_id=@tenant AND name=@name AND status<>'archived'",
            ct, ("tenant", tenantId), ("name", name)) is not null;
    }

    /// <summary>Reads whether the tenant has an unarchived channel subscription that would deliver the same.</summary>
    internal static async Task<bool> IsChannelTakenAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        SubscriptionDeclaration declaration,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.subscriptions
            WHERE tenant_id=@tenant AND pipeline_id=@pipeline AND status<>'archived' AND context=CAST(@context AS jsonb)
              AND schema IS NOT DISTINCT FROM CAST(@schema AS text) AND filter_key IS NOT DISTINCT FROM CAST(@filter AS text)
            LIMIT 1
            """, ct, ("tenant", declaration.TenantId), ("pipeline", declaration.PipelineId), ("context", StoreJson.Write(declaration.Context)),
            ("schema", declaration.Schema), ("filter", declaration.FilterKey)) is not null;
    }

    /// <summary>Inserts a channel subscription over a pipeline.</summary>
    internal static async Task InsertChannelAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid id,
        SubscriptionDeclaration declaration,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subscriptions(id,tenant_id,pipeline_id,type,mode_type,context,schema,filter_key,backfill_mode_type,backfill_since,created_at)
            VALUES(@id,@tenant,@pipeline,'channel','pull',CAST(@context AS jsonb),@schema,@filter,@backfill,@since,@now)
            """, ct, ("id", id), ("tenant", declaration.TenantId), ("pipeline", declaration.PipelineId), ("context", StoreJson.Write(declaration.Context)), ("schema", declaration.Schema),
            ("filter", declaration.FilterKey),
            ("backfill", declaration.BackfillModeType.ToString().ToLowerInvariant()), ("since", declaration.BackfillSinceUtc?.ToUniversalTime()), ("now", now));
    }

    /// <summary>Inserts a selector subscription at version 1; a taken name raises the unique violation.</summary>
    internal static async Task InsertSelectorAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid id,
        SubscriptionDeclaration declaration,
        DateTimeOffset? since,
        string selectorJson,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subscriptions(id,tenant_id,pipeline_id,type,mode_type,context,schema,backfill_mode_type,backfill_since,name,selector,selector_version,created_at)
            VALUES(@id,@tenant,NULL,'selector','pull',CAST(@context AS jsonb),@schema,@backfill,@since,@name,CAST(@selector AS jsonb),1,@now)
            """, ct, ("id", id), ("tenant", declaration.TenantId), ("context", StoreJson.Write(declaration.Context)), ("schema", declaration.Schema),
            ("backfill", declaration.BackfillModeType.ToString().ToLowerInvariant()), ("since", since), ("name", declaration.Name), ("selector", selectorJson), ("now", now));
    }

    /// <summary>Reads the deliverable posts a pipeline found that were first seen since the bound, by id.</summary>
    internal static async Task<List<SelectorCandidate>> ReadChannelCandidatesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid pipelineId,
        DateTimeOffset? sinceUtc,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, $"""
            SELECT DISTINCT p.id,p.revision FROM scfd.post_link_pipelines f JOIN scfd.post_links l ON l.id=f.link_id
            JOIN scfd.posts p ON p.id=l.post_id
            WHERE f.pipeline_id=@pipeline AND {Deliverable}
              AND l.retired_at IS NULL AND (CAST(@since AS timestamptz) IS NULL OR p.first_seen_at>=@since)
            ORDER BY p.id
            """, ReadUnseenCandidate, ct, ("pipeline", pipelineId), ("since", sinceUtc?.ToUniversalTime()));
    }

    /// <summary>Reads the deliverable posts first seen since the lower bound, oldest first.</summary>
    internal static async Task<List<SelectorCandidate>> ReadSelectorCandidatesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        DateTimeOffset? since,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, $"""
            SELECT p.id,p.revision FROM scfd.posts p
            WHERE {Deliverable}
              AND (CAST(@since AS timestamptz) IS NULL OR p.first_seen_at>=@since)
            ORDER BY p.first_seen_at,p.id
            """, ReadUnseenCandidate, ct, ("since", since));
    }

    private static SelectorCandidate ReadUnseenCandidate(NpgsqlDataReader reader)
    {
        return new(reader.GetGuid(0), reader.GetInt32(1), WasSeen: false, IsUnmatched: false);
    }

    /// <summary>Reads a page of a subscription's events past the cursor, below the snapshot horizon.</summary>
    internal static async Task<List<SubscriptionEventModel>> ReadEventsAsync(
        NpgsqlConnection connection,
        Guid subscriptionId,
        ulong transactionId,
        long rowId,
        int take,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(null, """
            SELECT e.tx::text,e.id,e.event_id,e.item_id,e.type,e.occurred_at,e.post_id,e.revision,e.link_id,e.run_id,e.reason,e.payload::text,e.matched::text
            FROM scfd.subscription_event e WHERE e.subscription_id=@subscription
              AND e.tx < pg_snapshot_xmin(pg_current_snapshot())
              AND (e.tx,e.id) > (CAST(@tx AS xid8),@row)
            ORDER BY e.tx,e.id LIMIT @limit
            """, reader => new SubscriptionEventModel
            {
                TransactionId = ulong.Parse(reader.GetString(0), CultureInfo.InvariantCulture), Id = reader.GetInt64(1), EventId = reader.GetGuid(2),
                ItemId = reader.GetString(3), Type = reader.GetString(4), OccurredAt = reader.GetFieldValue<DateTimeOffset>(5),
                PostId = reader.IsDBNull(6) ? null : reader.GetGuid(6), Revision = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                LinkId = reader.IsDBNull(8) ? null : reader.GetGuid(8), RunId = reader.IsDBNull(9) ? null : reader.GetGuid(9),
                Reason = reader.IsDBNull(10) ? null : reader.GetString(10),
                Payload = reader.IsDBNull(11) ? null : StoreJson.Deserialize<JsonElement>(reader, 11, JsonSerializerOptions.Default),
                Matched = reader.IsDBNull(12) ? null : StoreJson.Deserialize<StoredMatch>(reader, 12, JsonOptionsConstants.Default),
            }, ct, ("subscription", subscriptionId), ("tx", transactionId.ToString(CultureInfo.InvariantCulture)), ("row", rowId), ("limit", take));
    }

    /// <summary>Reads whether the subscription already stores the selector.</summary>
    internal static async Task<bool> IsSelectorStoredAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid id,
        string selectorJson,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, "SELECT selector = CAST(@selector AS jsonb) FROM scfd.subscriptions WHERE id=@id",
            ct, ("id", id), ("selector", selectorJson)) is true;
    }

    /// <summary>Stores a new selector and its version on the subscription.</summary>
    internal static async Task UpdateSelectorAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid id,
        string selectorJson,
        int version,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction, "UPDATE scfd.subscriptions SET selector=CAST(@selector AS jsonb),selector_version=@version WHERE id=@id",
            ct, ("id", id), ("selector", selectorJson), ("version", version));
    }

    /// <summary>Records one selector version in the history, with the window it re-judged and its writes.</summary>
    internal static Task<int> InsertSelectorVersionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subscriptionId,
        int version,
        string selector,
        DateTimeOffset? window,
        (int Considered, int NewMatches, int Unmatched, int Rematched, int Pending) counts,
        string? updatedBy,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,window_since,counts,updated_by,created_at)
            VALUES(@subscription,@version,CAST(@selector AS jsonb),@window,CAST(@counts AS jsonb),@by,@now)
            """, ct, ("subscription", subscriptionId), ("version", version), ("selector", selector), ("window", window), ("by", updatedBy), ("now", now),
            ("counts", StoreJson.Write(new { considered = counts.Considered, newMatches = counts.NewMatches, unmatched = counts.Unmatched, rematched = counts.Rematched, pending = counts.Pending })));
    }

    /// <summary>Reads the stored state of a subscription, or null when there is none.</summary>
    internal static async Task<string?> ReadStateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid id,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, "SELECT status FROM scfd.subscriptions WHERE id=@id", ct, ("id", id)) as string;
    }

    /// <summary>Stores a new state on the subscription.</summary>
    internal static async Task UpdateStateAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid id,
        string state,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction, "UPDATE scfd.subscriptions SET status=@state WHERE id=@id", ct,
            ("id", id), ("state", state));
    }

    /// <summary>Reads the fields an operation needs of one subscription, or null when none has the id.</summary>
    internal static async Task<SelectorSubscriptionModel?> ReadRowAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid id,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT id,tenant_id,type,status,name,selector::text,selector_version,schema,context::text
            FROM scfd.subscriptions WHERE id=@id
            """, ("id", id));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return !await reader.ReadAsync(ct) ? null : new SelectorSubscriptionModel
        {
            Id = reader.GetGuid(0), TenantId = reader.GetGuid(1), Type = reader.GetString(2), Status = reader.GetString(3),
            Name = reader.IsDBNull(4) ? null : reader.GetString(4),
            Selector = reader.IsDBNull(5) ? null : PostgresSelectorRepository.ReadSelector(reader, 5),
            Version = reader.IsDBNull(6) ? null : reader.GetInt32(6), Schema = reader.IsDBNull(7) ? null : reader.GetString(7),
            Context = StoreJson.Read(reader, 8, new Dictionary<string, string>()),
        };
    }

    /// <summary>Reads the tenants of the given subscriptions in one query; a missing id is absent.</summary>
    internal static async Task<Dictionary<Guid, Guid>> ReadTenantsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid[] ids,
        CancellationToken ct)
    {
        var tenants = new Dictionary<Guid, Guid>();
        await using var command = connection.Command(transaction, "SELECT id,tenant_id FROM scfd.subscriptions WHERE id=ANY(CAST(@ids AS uuid[]))", ("ids", ids));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) tenants[reader.GetGuid(0)] = reader.GetGuid(1);

        return tenants;
    }

    /// <summary>Reads the type of the newest content event the log holds of the post, or null when none.</summary>
    internal static async Task<string?> ReadNewestContentTypeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subscriptionId,
        Guid postId,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, $"""
            SELECT type FROM scfd.subscription_event WHERE subscription_id=@subscription AND post_id=@post AND type IN ({ContentTypes})
            ORDER BY id DESC LIMIT 1
            """, ct, ("subscription", subscriptionId), ("post", postId)) as string;
    }

    /// <summary>Reads the posts <paramref name="into"/> would adopt, flagging those it holds.</summary>
    internal static async Task<List<SelectorCandidate>> ReadAdoptionCandidatesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid into,
        Guid[] from,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, $"""
            WITH offered AS (
                SELECT DISTINCT newest.post_id FROM (
                    SELECT DISTINCT ON (e.subscription_id,e.post_id) e.post_id,e.type FROM scfd.subscription_event e
                    WHERE e.subscription_id=ANY(CAST(@from AS uuid[])) AND e.type IN ({ContentTypes})
                    ORDER BY e.subscription_id,e.post_id,e.id DESC) newest
                WHERE newest.type<>'post.unmatched')
            SELECT p.id,p.revision,EXISTS(SELECT 1 FROM scfd.subscription_event h WHERE h.subscription_id=@into AND h.post_id=p.id)
            FROM offered JOIN scfd.posts p ON p.id=offered.post_id
            WHERE {Deliverable}
            ORDER BY p.first_seen_at,p.id
            """, reader => new SelectorCandidate(reader.GetGuid(0), reader.GetInt32(1), reader.GetBoolean(2), IsUnmatched: false), ct, ("into", into), ("from", from));
    }

    /// <summary>Reads the channel subscriptions that hold the post or whose pipeline found it.</summary>
    /// <param name="connection">The connection the read runs on.</param>
    /// <param name="transaction">The transaction the read joins.</param>
    /// <param name="postId">The post.</param>
    /// <param name="pipelines">The pipelines to read the subscriptions of, or null for all.</param>
    /// <param name="shouldReadReceived">Whether to read the payload each subscription last received.</param>
    /// <param name="ct">Cancels the read.</param>
    internal static async Task<List<ChannelSubscription>> ReadChannelsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        IReadOnlyCollection<Guid>? pipelines,
        bool shouldReadReceived,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, """
            SELECT s.id,p.id,s.filter_key,previous.id IS NOT NULL,previous.payload->>'status',COALESCE(revision.type='post.unmatched',false),
                p.content_source_id,p.scope::text,CASE WHEN CAST(@received AS boolean) THEN previous.payload::text END
            FROM scfd.subscriptions s JOIN scfd.pipelines p ON p.id=s.pipeline_id
            LEFT JOIN LATERAL (SELECT e.id,e.payload FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id AND e.post_id=@post ORDER BY e.id DESC LIMIT 1) previous ON true
            LEFT JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e
                WHERE e.subscription_id=s.id AND e.post_id=@post AND e.type IN ('post.new','post.changed','post.extracted','post.unmatched')
                ORDER BY e.id DESC LIMIT 1) revision ON true
            WHERE s.status='active' AND (CAST(@pipelines AS uuid[]) IS NULL OR p.id=ANY(CAST(@pipelines AS uuid[])))
              AND (previous.id IS NOT NULL OR EXISTS(SELECT 1 FROM scfd.post_links l JOIN scfd.post_link_pipelines f ON f.link_id=l.id
                  WHERE l.post_id=@post AND l.retired_at IS NULL AND f.pipeline_id=p.id))
            """, reader => new ChannelSubscription(reader.GetGuid(0), reader.GetGuid(1), reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetBoolean(3), reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetBoolean(5), reader.GetGuid(6),
                StoreJson.Read(reader, 7, new PipelineScope()), reader.IsDBNull(8) ? null : reader.GetString(8)), ct, ("post", postId), ("received", shouldReadReceived), ("pipelines", pipelines?.ToArray()));
    }

    /// <summary>Reads the active subscriptions whose log holds the post and last matched it, oldest first.</summary>
    internal static async Task<List<(
        Guid Id,
        string? FilterKey,
        Guid ContentSourceId,
        PipelineScope Scope
    )>> ReadPostHoldersAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        CancellationToken ct)
    {
        var holders = new List<(Guid Id, string? FilterKey, Guid ContentSourceId, PipelineScope Scope)>();
        await using var command = connection.Command(transaction, """
            SELECT s.id,s.filter_key,p.content_source_id,p.scope::text
            FROM scfd.subscriptions s JOIN scfd.pipelines p ON p.id=s.pipeline_id
            JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e WHERE e.subscription_id=s.id AND e.post_id=@post
                AND e.type IN ('post.new','post.changed','post.extracted','post.unmatched') ORDER BY e.id DESC LIMIT 1) newest ON true
            WHERE s.status='active' AND newest.type<>'post.unmatched'
            ORDER BY s.created_at,s.id
            """, ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            holders.Add((reader.GetGuid(0), reader.IsDBNull(1) ? null : reader.GetString(1), reader.GetGuid(2),
                StoreJson.Read(reader, 3, new PipelineScope())));

        return holders;
    }

    /// <summary>Appends one event of a post revision to a subscription's log; a repeat writes nothing.</summary>
    /// <remarks>A post whose every link is a source the catalog turned off gets nothing, an unmatch included.</remarks>
    internal static Task<int> AppendEventAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subscriptionId,
        PostModel post,
        DeliveryEventType type,
        Guid? runId,
        Guid? linkId,
        string reason,
        DateTimeOffset at,
        string? matched,
        string? itemSuffix,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, InsertEventSql, ct, BuildEventParameters(subscriptionId, post, type, runId, linkId, reason, at, matched, itemSuffix));
    }

    /// <summary>Appends a chunk of events of stored posts to a subscription's log in one round trip, in order.</summary>
    /// <param name="connection">The connection that runs the batch.</param>
    /// <param name="transaction">The transaction the batch joins.</param>
    /// <param name="subscriptionId">The subscription the events belong to.</param>
    /// <param name="events">The events, in the order they enter the log.</param>
    /// <param name="at">The time the events are stamped with.</param>
    /// <param name="ct">Cancels the batch.</param>
    /// <returns>The events written of each type; a repeated item, or a post the catalog turned off, writes none.</returns>
    /// <remarks>Each event runs the insert of <see cref="AppendEventAsync"/>, one after another, in the order given.</remarks>
    internal static async Task<IReadOnlyDictionary<DeliveryEventType, int>> AppendEventRangeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subscriptionId,
        IReadOnlyList<DeliveryBackfillEvent> events,
        DateTimeOffset at,
        CancellationToken ct)
    {
        var written = new Dictionary<DeliveryEventType, int>();

        if (events.Count == 0) return written;

        await using var batch = new NpgsqlBatch(connection, transaction);
        foreach (var item in events)
        {
            var command = new NpgsqlBatchCommand(InsertEventSql);
            foreach (var (name, value) in BuildEventParameters(subscriptionId, item.Post, item.Type, null, null, item.Reason, at, item.Matched, item.ItemSuffix))
                command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            batch.BatchCommands.Add(command);
        }
        await batch.ExecuteNonQueryAsync(ct);
        for (var index = 0; index < events.Count; index++)
            written[events[index].Type] = written.GetValueOrDefault(events[index].Type) + batch.BatchCommands[index].RecordsAffected;

        return written;
    }

    /// <summary>Returns the id a reader knows an event's content by: stable, and one per type and suffix.</summary>
    internal static string ToItemId(
        PostModel post,
        DeliveryEventType type,
        string? itemSuffix)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{post.Id:N}:{post.Revision}:{type.ToText()}{itemSuffix}"))).ToLowerInvariant();
    }

    private static (string Name, object? Value)[] BuildEventParameters(
        Guid subscriptionId,
        PostModel post,
        DeliveryEventType type,
        Guid? runId,
        Guid? linkId,
        string reason,
        DateTimeOffset at,
        string? matched,
        string? itemSuffix)
    {
        return
        [
            ("subscription", subscriptionId), ("event", Guid.CreateVersion7(at)),
            ("item", ToItemId(post, type, itemSuffix)),
            ("type", type.ToText()), ("post", post.Id), ("key", post.Id.ToString("N")), ("revision", post.Revision), ("link", linkId),
            ("run", runId), ("reason", reason), ("at", at), ("payload", StoreJson.Write(post)), ("matched", matched),
        ];
    }

    /// <summary>Maps the current row of a <see cref="Columns"/> read.</summary>
    internal static SubscriptionModel ReadSubscription(NpgsqlDataReader reader)
    {
        return new()
        {
            Id = reader.GetGuid(0), TenantId = reader.GetGuid(1), PipelineId = reader.IsDBNull(2) ? null : reader.GetGuid(2),
            Type = Enum.Parse<SubscriptionType>(reader.GetString(9), true),
            ModeType = DeliveryModeType.Pull, Context = StoreJson.Read(reader, 3, new Dictionary<string, string>()),
            Schema = reader.IsDBNull(4) ? null : reader.GetString(4), BackfillModeType = Enum.Parse<BackfillModeType>(reader.GetString(5), true),
            Status = Enum.Parse<SubscriptionStatus>(reader.GetString(6), true), CreatedAtUtc = reader.GetFieldValue<DateTimeOffset>(7),
            FilterKey = reader.IsDBNull(8) ? null : reader.GetString(8),
            Name = reader.IsDBNull(10) ? null : reader.GetString(10),
            Selector = reader.IsDBNull(11) ? null : PostgresSelectorRepository.ReadSelector(reader, 11),
            SelectorVersion = reader.IsDBNull(12) ? null : reader.GetInt32(12),
            Rules = StoreJson.Read<string[]>(reader, 13, []),
        };
    }
}
