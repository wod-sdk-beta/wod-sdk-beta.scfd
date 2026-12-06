using System.Globalization;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents one <c>scfd.subscription_event</c> row a pull reads, its payload and its match still as stored text.</summary>
/// <param name="TransactionId">The writing transaction's id, the first half of the cursor.</param>
/// <param name="Id">The row id, the second half of the cursor.</param>
/// <param name="EventId">The event's identifier.</param>
/// <param name="ItemId">The item the event is about.</param>
/// <param name="Type">The stored event type.</param>
/// <param name="OccurredAt">When the event occurred.</param>
/// <param name="PostId">The post, or null for an event of none.</param>
/// <param name="Revision">The post's revision, or null.</param>
/// <param name="LinkId">The link, or null.</param>
/// <param name="RunId">The run, or null.</param>
/// <param name="Reason">The reason, or null.</param>
/// <param name="Payload">The stored payload as JSON text, or null.</param>
/// <param name="Matched">The stored match as JSON text, or null.</param>
internal sealed record SubscriptionEventRow(ulong TransactionId, long Id, Guid EventId, string ItemId, string Type, DateTimeOffset OccurredAt,
    Guid? PostId, int? Revision, Guid? LinkId, Guid? RunId, string? Reason, string? Payload, string? Matched);

/// <summary>Represents what a selector change reads of its subscription.</summary>
/// <param name="Kind">The stored subscription kind.</param>
/// <param name="State">The stored subscription state.</param>
/// <param name="Schema">The consumer schema the subscription asked for, or null.</param>
/// <param name="Context">The subscription's routing context.</param>
/// <param name="SelectorVersion">The stored selector's version, or null for a channel.</param>
internal sealed record SubscriptionSelectorState(string Kind, string State, string? Schema, IReadOnlyDictionary<string, string> Context,
    int? SelectorVersion);

/// <summary>Represents the stored fields a selector subscription's operations read.</summary>
/// <param name="Id">The subscription's identifier.</param>
/// <param name="TenantId">The owning tenant.</param>
/// <param name="Kind">The stored subscription kind.</param>
/// <param name="State">The stored subscription state.</param>
/// <param name="Name">The selector subscription's name, or null for a channel.</param>
/// <param name="Selector">The stored selector, or null for a channel.</param>
/// <param name="Version">The stored selector's version, or null for a channel.</param>
/// <param name="Schema">The consumer schema the subscription asked for, or null.</param>
/// <param name="Context">The subscription's routing context.</param>
internal sealed record SubscriptionRow(Guid Id, Guid TenantId, string Kind, string State, string? Name, SubscriptionSelector? Selector,
    int? Version, string? Schema, IReadOnlyDictionary<string, string> Context)
{
    internal string Label => Name ?? Id.ToString();
}

/// <summary>Holds the SQL over a subscription: <c>scfd.subscriptions</c>, its selector versions and the tenant it belongs to.</summary>
internal static class PostgresSubscriptionRepository
{
    /// <summary>The event types that carry a post's content, quoted for an <c>IN</c> list.</summary>
    private const string ContentTypes = "'post.new','post.changed','post.extracted','post.unmatched'";

    private const string Columns =
        "id,tenant_id,pipeline_id,context::text,schema,backfill,state,created_at,filter_key,kind,name,selector::text,selector_version";

    /// <summary>Reads one subscription, or null when none has the id.</summary>
    internal static async Task<SubscriptionModel?> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid id, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"SELECT {Columns} FROM scfd.subscriptions WHERE id=@id", ("id", id));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return !await reader.ReadAsync(ct) ? null : Map(reader);
    }

    /// <summary>Reads the subscriptions of a tenant, or of every tenant when <paramref name="tenantId"/> is null, oldest first.</summary>
    internal static async Task<List<SubscriptionModel>> ListAsync(NpgsqlConnection connection, Guid? tenantId, CancellationToken ct)
    {
        var subscriptions = new List<SubscriptionModel>();
        await using var command = connection.Command(null, $"""
            SELECT {Columns} FROM scfd.subscriptions
            WHERE CAST(@tenant AS uuid) IS NULL OR tenant_id=@tenant ORDER BY created_at,id
            """, ("tenant", tenantId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) subscriptions.Add(Map(reader));

        return subscriptions;
    }

    /// <summary>Reads whether the tenant exists and is active.</summary>
    internal static async Task<bool> IsTenantActiveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid tenantId, CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.tenants WHERE id=@id AND state='active'", ct, ("id", tenantId)) is not null;

    /// <summary>Reads the stored scope of a pipeline as JSON text, or null when there is no such pipeline.</summary>
    internal static async Task<string?> ReadPipelineScopeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid pipelineId,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, "SELECT scope::text FROM scfd.pipelines WHERE id=@pipeline",
            ct, ("pipeline", pipelineId)) as string;

    /// <summary>Reads whether the tenant has a subscription of the name that is not archived.</summary>
    internal static async Task<bool> IsNameTakenAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid tenantId, string? name,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, "SELECT 1 FROM scfd.subscriptions WHERE tenant_id=@tenant AND name=@name AND state<>'archived'",
            ct, ("tenant", tenantId), ("name", name)) is not null;

    /// <summary>Inserts a channel subscription over a pipeline.</summary>
    internal static async Task InsertChannelAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id,
        SubscriptionDeclaration declaration, DateTimeOffset now, CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subscriptions(id,tenant_id,pipeline_id,kind,mode,context,schema,filter_key,backfill,backfill_since,created_at)
            VALUES(@id,@tenant,@pipeline,'channel','pull',CAST(@context AS jsonb),@schema,@filter,@backfill,@since,@now)
            """, ct, ("id", id), ("tenant", declaration.TenantId), ("pipeline", declaration.PipelineId), ("context", StoreJson.Write(declaration.Context)), ("schema", declaration.Schema),
            ("filter", declaration.FilterKey),
            ("backfill", declaration.Backfill.ToString().ToLowerInvariant()), ("since", declaration.BackfillSinceUtc?.ToUniversalTime()), ("now", now));

    /// <summary>Inserts a selector subscription at its first version; a taken name raises the unique violation.</summary>
    internal static async Task InsertSelectorAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id,
        SubscriptionDeclaration declaration, DateTimeOffset? since, string selectorJson, DateTimeOffset now, CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subscriptions(id,tenant_id,pipeline_id,kind,mode,context,schema,backfill,backfill_since,name,selector,selector_version,created_at)
            VALUES(@id,@tenant,NULL,'selector','pull',CAST(@context AS jsonb),@schema,@backfill,@since,@name,CAST(@selector AS jsonb),1,@now)
            """, ct, ("id", id), ("tenant", declaration.TenantId), ("context", StoreJson.Write(declaration.Context)), ("schema", declaration.Schema),
            ("backfill", declaration.Backfill.ToString().ToLowerInvariant()), ("since", since), ("name", declaration.Name), ("selector", selectorJson), ("now", now));

    /// <summary>Reads the live posts a pipeline's source holds, with the url of each link, that were first seen since the lower bound.</summary>
    internal static async Task<List<(Guid PostId, string Url)>> ReadChannelPostsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid? pipelineId, DateTimeOffset? sinceUtc, CancellationToken ct)
    {
        var rows = new List<(Guid PostId, string Url)>();
        await using var command = connection.Command(transaction, """
            SELECT DISTINCT p.id,l.url FROM scfd.posts p JOIN scfd.post_links l ON l.post_id=p.id
            JOIN scfd.pipelines q ON q.post_source_id=l.post_source_id
            WHERE q.id=@pipeline AND p.merged_into IS NULL AND p.state='live'
              AND l.retired_at IS NULL AND (CAST(@since AS timestamptz) IS NULL OR p.first_seen_at>=@since)
            ORDER BY p.id
            """, ("pipeline", pipelineId), ("since", sinceUtc?.ToUniversalTime()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            rows.Add((reader.GetGuid(0), reader.GetString(1)));

        return rows;
    }

    /// <summary>Reads the live posts first seen since the lower bound, oldest first.</summary>
    internal static async Task<List<Guid>> ReadLivePostIdsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateTimeOffset? since,
        CancellationToken ct)
    {
        var posts = new List<Guid>();
        await using var command = connection.Command(transaction, """
            SELECT p.id FROM scfd.posts p
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL AND p.state='live'
              AND (CAST(@since AS timestamptz) IS NULL OR p.first_seen_at>=@since)
            ORDER BY p.first_seen_at,p.id
            """, ("since", since));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) posts.Add(reader.GetGuid(0));

        return posts;
    }

    /// <summary>Reads a page of a subscription's events past the cursor, <paramref name="take"/> at most, from the committed
    /// transactions below the snapshot horizon.</summary>
    internal static async Task<List<SubscriptionEventRow>> ReadEventsAsync(NpgsqlConnection connection, Guid subscriptionId, ulong transactionId,
        long rowId, int take, CancellationToken ct)
    {
        var rows = new List<SubscriptionEventRow>();
        await using var command = connection.Command(null, """
            SELECT e.tx::text,e.id,e.event_id,e.item_id,e.type,e.occurred_at,e.post_id,e.revision,e.link_id,e.run_id,e.reason,e.payload::text,e.matched::text
            FROM scfd.subscription_event e WHERE e.subscription_id=@subscription
              AND e.tx < pg_snapshot_xmin(pg_current_snapshot())
              AND (e.tx,e.id) > (CAST(@tx AS xid8),@row)
            ORDER BY e.tx,e.id LIMIT @limit
            """, ("subscription", subscriptionId), ("tx", transactionId.ToString(CultureInfo.InvariantCulture)), ("row", rowId), ("limit", take));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            rows.Add(new SubscriptionEventRow(ulong.Parse(reader.GetString(0), CultureInfo.InvariantCulture), reader.GetInt64(1), reader.GetGuid(2),
                reader.GetString(3), reader.GetString(4), reader.GetFieldValue<DateTimeOffset>(5), reader.IsDBNull(6) ? null : reader.GetGuid(6),
                reader.IsDBNull(7) ? null : reader.GetInt32(7), reader.IsDBNull(8) ? null : reader.GetGuid(8), reader.IsDBNull(9) ? null : reader.GetGuid(9),
                reader.IsDBNull(10) ? null : reader.GetString(10), reader.IsDBNull(11) ? null : reader.GetString(11),
                reader.IsDBNull(12) ? null : reader.GetString(12)));

        return rows;
    }

    /// <summary>Reads what a selector change needs of the subscription, or null when there is none.</summary>
    internal static async Task<SubscriptionSelectorState?> ReadSelectorStateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction,
            "SELECT kind,state,schema,context::text,selector_version FROM scfd.subscriptions WHERE id=@id", ("id", id));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct)) return null;

        return new SubscriptionSelectorState(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2),
            StoreJson.Read(reader.GetString(3), new Dictionary<string, string>()), reader.IsDBNull(4) ? null : reader.GetInt32(4));
    }

    /// <summary>Reads whether the subscription already stores the selector.</summary>
    internal static async Task<bool> IsSelectorStoredAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, string selectorJson,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, "SELECT selector = CAST(@selector AS jsonb) FROM scfd.subscriptions WHERE id=@id",
            ct, ("id", id), ("selector", selectorJson)) is true;

    /// <summary>Stores a new selector and its version on the subscription.</summary>
    internal static async Task UpdateSelectorAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, string selectorJson, int version,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, "UPDATE scfd.subscriptions SET selector=CAST(@selector AS jsonb),selector_version=@version WHERE id=@id",
            ct, ("id", id), ("selector", selectorJson), ("version", version));

    /// <summary>Records one selector version in the subscription's history, with the window it re-judged and what that wrote.</summary>
    internal static Task<int> InsertSelectorVersionAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid subscriptionId, int version,
        string selector, DateTimeOffset? window, (int Considered, int NewMatches, int Unmatched, int Rematched, int Pending) counts, string? updatedBy,
        DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,window_since,counts,updated_by,created_at)
            VALUES(@subscription,@version,CAST(@selector AS jsonb),@window,CAST(@counts AS jsonb),@by,@now)
            """, ct, ("subscription", subscriptionId), ("version", version), ("selector", selector), ("window", window), ("by", updatedBy), ("now", now),
            ("counts", StoreJson.Write(new { considered = counts.Considered, newMatches = counts.NewMatches, unmatched = counts.Unmatched, rematched = counts.Rematched, pending = counts.Pending })));

    /// <summary>Reads the stored state of a subscription, or null when there is none.</summary>
    internal static async Task<string?> ReadStateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, CancellationToken ct) =>
        await connection.ScalarAsync(transaction, "SELECT state FROM scfd.subscriptions WHERE id=@id", ct, ("id", id)) as string;

    /// <summary>Stores a new state on the subscription.</summary>
    internal static async Task UpdateStateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, string state, CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, "UPDATE scfd.subscriptions SET state=@state WHERE id=@id", ct,
            ("id", id), ("state", state));

    /// <summary>Reads the fields an operation needs of one subscription, or null when none has the id.</summary>
    internal static async Task<SubscriptionRow?> ReadRowAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT id,tenant_id,kind,state,name,selector::text,selector_version,schema,context::text
            FROM scfd.subscriptions WHERE id=@id
            """, ("id", id));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return !await reader.ReadAsync(ct) ? null : new SubscriptionRow(reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2), reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : PostgresSelectorRepository.ReadSelector(reader.GetString(5)),
            reader.IsDBNull(6) ? null : reader.GetInt32(6), reader.IsDBNull(7) ? null : reader.GetString(7),
            StoreJson.Read(reader.GetString(8), new Dictionary<string, string>()));
    }

    /// <summary>Reads the tenants of the given subscriptions in one query, keyed by subscription id; a missing id is absent.</summary>
    internal static async Task<Dictionary<Guid, Guid>> ReadTenantsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid[] ids, CancellationToken ct)
    {
        var tenants = new Dictionary<Guid, Guid>();
        await using var command = connection.Command(transaction, "SELECT id,tenant_id FROM scfd.subscriptions WHERE id=ANY(CAST(@ids AS uuid[]))", ("ids", ids));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) tenants[reader.GetGuid(0)] = reader.GetGuid(1);

        return tenants;
    }

    /// <summary>Reads the type of the newest content event the subscription's log holds of the post, or null when it holds none.</summary>
    internal static async Task<string?> ReadNewestContentTypeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid subscriptionId,
        Guid postId, CancellationToken ct) =>
        await connection.ScalarAsync(transaction, $"""
            SELECT type FROM scfd.subscription_event WHERE subscription_id=@subscription AND post_id=@post AND type IN ({ContentTypes})
            ORDER BY id DESC LIMIT 1
            """, ct, ("subscription", subscriptionId), ("post", postId)) as string;

    /// <summary>Reads the live posts a selector subscription would adopt from others: those whose newest content event in one of
    /// <paramref name="from"/> is not an unmatch, each with whether <paramref name="into"/> already holds it.</summary>
    internal static async Task<List<(Guid PostId, bool IsHeld)>> ReadAdoptionCandidatesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid into, Guid[] from, CancellationToken ct)
    {
        var candidates = new List<(Guid PostId, bool IsHeld)>();
        await using var command = connection.Command(transaction, $"""
            SELECT p.id,EXISTS(SELECT 1 FROM scfd.subscription_event h WHERE h.subscription_id=@into AND h.post_id=p.id)
            FROM scfd.posts p
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL AND p.state='live'
              AND EXISTS(SELECT 1 FROM unnest(CAST(@from AS uuid[])) AS f(id)
                  CROSS JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e
                      WHERE e.subscription_id=f.id AND e.post_id=p.id AND e.type IN ({ContentTypes}) ORDER BY e.id DESC LIMIT 1) newest
                  WHERE newest.type<>'post.unmatched')
            ORDER BY p.first_seen_at,p.id
            """, ("into", into), ("from", from));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add((reader.GetGuid(0), reader.GetBoolean(1)));

        return candidates;
    }

    /// <summary>Maps the current row of a <see cref="Columns"/> read.</summary>
    private static SubscriptionModel Map(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0), TenantId = reader.GetGuid(1), PipelineId = reader.IsDBNull(2) ? null : reader.GetGuid(2),
        Kind = Enum.Parse<SubscriptionKind>(reader.GetString(9), true),
        Mode = DeliveryMode.Pull, Context = StoreJson.Read(reader.GetString(3), new Dictionary<string, string>()),
        Schema = reader.IsDBNull(4) ? null : reader.GetString(4), Backfill = Enum.Parse<BackfillMode>(reader.GetString(5), true),
        State = Enum.Parse<SubscriptionState>(reader.GetString(6), true), CreatedAtUtc = reader.GetFieldValue<DateTimeOffset>(7),
        FilterKey = reader.IsDBNull(8) ? null : reader.GetString(8),
        Name = reader.IsDBNull(10) ? null : reader.GetString(10),
        Selector = reader.IsDBNull(11) ? null : PostgresSelectorRepository.ReadSelector(reader.GetString(11)),
        SelectorVersion = reader.IsDBNull(12) ? null : reader.GetInt32(12),
    };
}
