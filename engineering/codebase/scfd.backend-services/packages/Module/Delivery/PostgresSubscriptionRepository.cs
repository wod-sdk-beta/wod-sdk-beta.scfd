using System.Globalization;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Holds the SQL over <c>scfd.subscriptions</c>, its selector versions and its tenant.</summary>
internal static class PostgresSubscriptionRepository
{
    /// <summary>The event types that carry a post's content, quoted for an <c>IN</c> list.</summary>
    private const string ContentTypes = "'post.new','post.changed','post.extracted','post.unmatched'";

    /// <summary>The condition, over alias <c>p</c>, that a post a subscription never held may be delivered now.</summary>
    /// <remarks>A suspect post may still be there, and its payload carries the status.</remarks>
    internal const string Deliverable = "p.merged_into IS NULL AND p.purged_at IS NULL AND p.status IN ('live','suspect')";

    private const string Columns =
        "id,tenant_id,pipeline_id,context::text,schema,backfill_mode_type,status,created_at,filter_key,type,name,selector::text,selector_version,rules::text";

    /// <summary>Reads one subscription, or null when none has the id.</summary>
    internal static async Task<SubscriptionModel?> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid id, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"SELECT {Columns} FROM scfd.subscriptions WHERE id=@id", ("id", id));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return !await reader.ReadAsync(ct) ? null : Map(reader);
    }

    /// <summary>Reads a tenant's subscriptions, or all if <paramref name="tenantId"/> is null, oldest first.</summary>
    internal static async Task<List<SubscriptionModel>> ListAsync(NpgsqlConnection connection, Guid? tenantId, CancellationToken ct)
    {
        return await connection.ListAsync(null, $"""
            SELECT {Columns} FROM scfd.subscriptions
            WHERE CAST(@tenant AS uuid) IS NULL OR tenant_id=@tenant ORDER BY created_at,id
            """, reader => Map(reader), ct, ("tenant", tenantId));
    }

    /// <summary>Reads whether the tenant exists and is active.</summary>
    internal static async Task<bool> IsTenantActiveAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid tenantId, CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.tenants WHERE id=@id AND status='active'", ct, ("id", tenantId)) is not null;

    /// <summary>Reads the source and scope of a pipeline, or null when there is no such pipeline.</summary>
    internal static async Task<(Guid ContentSourceId, PipelineScope Scope)?> ReadPipelineSectionAsync(NpgsqlConnection connection,
        NpgsqlTransaction? transaction, Guid pipelineId, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, "SELECT content_source_id,scope::text FROM scfd.pipelines WHERE id=@pipeline", ("pipeline", pipelineId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetGuid(0), StoreJson.Read(reader.GetString(1), new PipelineScope())) : null;
    }

    /// <summary>Reads whether the tenant has a subscription of the name that is not archived.</summary>
    internal static async Task<bool> IsNameTakenAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid tenantId, string? name,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, "SELECT 1 FROM scfd.subscriptions WHERE tenant_id=@tenant AND name=@name AND status<>'archived'",
            ct, ("tenant", tenantId), ("name", name)) is not null;

    /// <summary>Reads whether the tenant has an unarchived channel subscription that would deliver the same.</summary>
    internal static async Task<bool> IsChannelTakenAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        SubscriptionDeclaration declaration, CancellationToken ct) =>
        await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.subscriptions
            WHERE tenant_id=@tenant AND pipeline_id=@pipeline AND status<>'archived' AND context=CAST(@context AS jsonb)
              AND schema IS NOT DISTINCT FROM CAST(@schema AS text) AND filter_key IS NOT DISTINCT FROM CAST(@filter AS text)
            LIMIT 1
            """, ct, ("tenant", declaration.TenantId), ("pipeline", declaration.PipelineId), ("context", StoreJson.Write(declaration.Context)),
            ("schema", declaration.Schema), ("filter", declaration.FilterKey)) is not null;

    /// <summary>Inserts a channel subscription over a pipeline.</summary>
    internal static async Task InsertChannelAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id,
        SubscriptionDeclaration declaration, DateTimeOffset now, CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subscriptions(id,tenant_id,pipeline_id,type,mode_type,context,schema,filter_key,backfill_mode_type,backfill_since,created_at)
            VALUES(@id,@tenant,@pipeline,'channel','pull',CAST(@context AS jsonb),@schema,@filter,@backfill,@since,@now)
            """, ct, ("id", id), ("tenant", declaration.TenantId), ("pipeline", declaration.PipelineId), ("context", StoreJson.Write(declaration.Context)), ("schema", declaration.Schema),
            ("filter", declaration.FilterKey),
            ("backfill", declaration.BackfillModeType.ToString().ToLowerInvariant()), ("since", declaration.BackfillSinceUtc?.ToUniversalTime()), ("now", now));

    /// <summary>Inserts a selector subscription at version 1; a taken name raises the unique violation.</summary>
    internal static async Task InsertSelectorAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id,
        SubscriptionDeclaration declaration, DateTimeOffset? since, string selectorJson, DateTimeOffset now, CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.subscriptions(id,tenant_id,pipeline_id,type,mode_type,context,schema,backfill_mode_type,backfill_since,name,selector,selector_version,created_at)
            VALUES(@id,@tenant,NULL,'selector','pull',CAST(@context AS jsonb),@schema,@backfill,@since,@name,CAST(@selector AS jsonb),1,@now)
            """, ct, ("id", id), ("tenant", declaration.TenantId), ("context", StoreJson.Write(declaration.Context)), ("schema", declaration.Schema),
            ("backfill", declaration.BackfillModeType.ToString().ToLowerInvariant()), ("since", since), ("name", declaration.Name), ("selector", selectorJson), ("now", now));

    /// <summary>Reads the deliverable posts a pipeline found that were first seen since the bound, by id.</summary>
    internal static async Task<List<SelectorCandidate>> ReadChannelCandidatesAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid pipelineId, DateTimeOffset? sinceUtc, CancellationToken ct)
    {
        return await connection.ListAsync(transaction, $"""
            SELECT DISTINCT p.id,p.revision FROM scfd.post_link_pipelines f JOIN scfd.post_links l ON l.id=f.link_id
            JOIN scfd.posts p ON p.id=l.post_id
            WHERE f.pipeline_id=@pipeline AND {Deliverable}
              AND l.retired_at IS NULL AND (CAST(@since AS timestamptz) IS NULL OR p.first_seen_at>=@since)
            ORDER BY p.id
            """, Unseen, ct, ("pipeline", pipelineId), ("since", sinceUtc?.ToUniversalTime()));
    }

    /// <summary>Reads the deliverable posts first seen since the lower bound, oldest first.</summary>
    internal static async Task<List<SelectorCandidate>> ReadSelectorCandidatesAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, DateTimeOffset? since,
        CancellationToken ct)
    {
        return await connection.ListAsync(transaction, $"""
            SELECT p.id,p.revision FROM scfd.posts p
            WHERE {Deliverable}
              AND (CAST(@since AS timestamptz) IS NULL OR p.first_seen_at>=@since)
            ORDER BY p.first_seen_at,p.id
            """, Unseen, ct, ("since", since));
    }

    private static SelectorCandidate Unseen(NpgsqlDataReader reader) => new(reader.GetGuid(0), reader.GetInt32(1), WasSeen: false, IsUnmatched: false);

    /// <summary>Reads a page of a subscription's events past the cursor, below the snapshot horizon.</summary>
    internal static async Task<List<SubscriptionEventModel>> ReadEventsAsync(NpgsqlConnection connection, Guid subscriptionId, ulong transactionId,
        long rowId, int take, CancellationToken ct)
    {
        return await connection.ListAsync(null, """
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
                Reason = reader.IsDBNull(10) ? null : reader.GetString(10), Payload = reader.IsDBNull(11) ? null : reader.GetString(11),
                Matched = reader.IsDBNull(12) ? null : reader.GetString(12),
            }, ct, ("subscription", subscriptionId), ("tx", transactionId.ToString(CultureInfo.InvariantCulture)), ("row", rowId), ("limit", take));
    }

    /// <summary>Reads whether the subscription already stores the selector.</summary>
    internal static async Task<bool> IsSelectorStoredAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid id, string selectorJson,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction, "SELECT selector = CAST(@selector AS jsonb) FROM scfd.subscriptions WHERE id=@id",
            ct, ("id", id), ("selector", selectorJson)) is true;

    /// <summary>Stores a new selector and its version on the subscription.</summary>
    internal static async Task UpdateSelectorAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, string selectorJson, int version,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, "UPDATE scfd.subscriptions SET selector=CAST(@selector AS jsonb),selector_version=@version WHERE id=@id",
            ct, ("id", id), ("selector", selectorJson), ("version", version));

    /// <summary>Records one selector version in the history, with the window it re-judged and its writes.</summary>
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
        await connection.ScalarAsync(transaction, "SELECT status FROM scfd.subscriptions WHERE id=@id", ct, ("id", id)) as string;

    /// <summary>Stores a new state on the subscription.</summary>
    internal static async Task UpdateStateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid id, string state, CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, "UPDATE scfd.subscriptions SET status=@state WHERE id=@id", ct,
            ("id", id), ("state", state));

    /// <summary>Reads the fields an operation needs of one subscription, or null when none has the id.</summary>
    internal static async Task<SelectorSubscriptionModel?> ReadRowAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid id, CancellationToken ct)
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
            Selector = reader.IsDBNull(5) ? null : PostgresSelectorRepository.ReadSelector(reader.GetString(5)),
            Version = reader.IsDBNull(6) ? null : reader.GetInt32(6), Schema = reader.IsDBNull(7) ? null : reader.GetString(7),
            Context = StoreJson.Read(reader.GetString(8), new Dictionary<string, string>()),
        };
    }

    /// <summary>Reads the tenants of the given subscriptions in one query; a missing id is absent.</summary>
    internal static async Task<Dictionary<Guid, Guid>> ReadTenantsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, Guid[] ids, CancellationToken ct)
    {
        var tenants = new Dictionary<Guid, Guid>();
        await using var command = connection.Command(transaction, "SELECT id,tenant_id FROM scfd.subscriptions WHERE id=ANY(CAST(@ids AS uuid[]))", ("ids", ids));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) tenants[reader.GetGuid(0)] = reader.GetGuid(1);

        return tenants;
    }

    /// <summary>Reads the type of the newest content event the log holds of the post, or null when none.</summary>
    internal static async Task<string?> ReadNewestContentTypeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid subscriptionId,
        Guid postId, CancellationToken ct) =>
        await connection.ScalarAsync(transaction, $"""
            SELECT type FROM scfd.subscription_event WHERE subscription_id=@subscription AND post_id=@post AND type IN ({ContentTypes})
            ORDER BY id DESC LIMIT 1
            """, ct, ("subscription", subscriptionId), ("post", postId)) as string;

    /// <summary>Reads the posts <paramref name="into"/> would adopt, flagging those it holds.</summary>
    internal static async Task<List<SelectorCandidate>> ReadAdoptionCandidatesAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid into, Guid[] from, CancellationToken ct)
    {
        return await connection.ListAsync(transaction, $"""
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

    /// <summary>Maps the current row of a <see cref="Columns"/> read.</summary>
    private static SubscriptionModel Map(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0), TenantId = reader.GetGuid(1), PipelineId = reader.IsDBNull(2) ? null : reader.GetGuid(2),
        Type = Enum.Parse<SubscriptionType>(reader.GetString(9), true),
        ModeType = DeliveryModeType.Pull, Context = StoreJson.Read(reader.GetString(3), new Dictionary<string, string>()),
        Schema = reader.IsDBNull(4) ? null : reader.GetString(4), BackfillModeType = Enum.Parse<BackfillModeType>(reader.GetString(5), true),
        Status = Enum.Parse<SubscriptionStatus>(reader.GetString(6), true), CreatedAtUtc = reader.GetFieldValue<DateTimeOffset>(7),
        FilterKey = reader.IsDBNull(8) ? null : reader.GetString(8),
        Name = reader.IsDBNull(10) ? null : reader.GetString(10),
        Selector = reader.IsDBNull(11) ? null : PostgresSelectorRepository.ReadSelector(reader.GetString(11)),
        SelectorVersion = reader.IsDBNull(12) ? null : reader.GetInt32(12),
        Rules = StoreJson.Read<string[]>(reader.GetString(13), []),
    };
}
