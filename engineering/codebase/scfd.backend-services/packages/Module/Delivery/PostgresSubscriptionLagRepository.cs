using System.Globalization;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents a subscription with the furthest event its tenant's pulls returned.</summary>
/// <param name="Subscription">The subscription, without its lag.</param>
/// <param name="LastReadAtUtc">When the last marked pull ran, or null when none did.</param>
/// <param name="TransactionId">The transaction of the furthest event, or 0.</param>
/// <param name="RowId">The row id of the furthest event, or 0.</param>
internal sealed record SubscriptionReader(
    SubscriptionModel Subscription,
    DateTimeOffset? LastReadAtUtc,
    ulong TransactionId,
    long RowId);

/// <summary>Accesses how far a subscription's log was read and how much waits.</summary>
internal static class PostgresSubscriptionLagRepository
{
    /// <summary>The seconds a mark may take before the pull goes on without it.</summary>
    private const int MarkTimeoutSeconds = 1;

    /// <summary>The events over alias <c>e</c> that the next pull of subscription <c>s</c> reads, in its order.</summary>
    private const string Waiting = """
        FROM scfd.subscription_event e WHERE e.subscription_id=s.id AND e.tx<pg_snapshot_xmin(pg_current_snapshot())
          AND (e.tx,e.id)>(s.last_read_tx,s.last_read_id) ORDER BY e.tx,e.id
        """;

    /// <summary>Gets all subscriptions of the id and the tenant, each null for any, with their lag, oldest first.</summary>
    internal static async Task<List<SubscriptionModel>> GetAllAsync(
        NpgsqlConnection connection,
        Guid? id,
        Guid? tenantId,
        CancellationToken ct)
    {
        await using var batch = new NpgsqlBatch(connection);
        // Without a sort the count walks the log's own index and stops; a planner without statistics sorts the whole log.
        batch.BatchCommands.Add(new("SELECT set_config('enable_sort','off',true)"));
        batch.BatchCommands.Add(new($"""
            SELECT {PostgresSubscriptionRepository.Columns},last_read_at,counted.pending,oldest.occurred_at
            FROM scfd.subscriptions s
            CROSS JOIN LATERAL (SELECT count(*) FROM (SELECT 1 {Waiting} LIMIT @limit) waiting) counted(pending)
            LEFT JOIN LATERAL (SELECT e.occurred_at {Waiting} LIMIT 1) oldest ON true
            WHERE (CAST(@id AS uuid) IS NULL OR s.id=@id) AND (CAST(@tenant AS uuid) IS NULL OR s.tenant_id=@tenant)
            ORDER BY s.created_at,s.id
            """)
        {
            Parameters = { new("id", (object?)id ?? DBNull.Value), new("tenant", (object?)tenantId ?? DBNull.Value), new("limit", DeliveryConstants.MaxPendingCount + 1) },
        });
        var found = new List<SubscriptionModel>();
        await using var reader = await batch.ExecuteReaderAsync(ct);
        await reader.NextResultAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            long pending = reader.GetInt64(15);
            found.Add(PostgresSubscriptionRepository.ReadSubscription(reader) with
            {
                LastReadAtUtc = reader.IsDBNull(14) ? null : reader.GetFieldValue<DateTimeOffset>(14),
                Pending = (int)Math.Min(pending, DeliveryConstants.MaxPendingCount), HasMorePending = pending > DeliveryConstants.MaxPendingCount,
                OldestPendingAtUtc = reader.IsDBNull(16) ? null : reader.GetFieldValue<DateTimeOffset>(16),
            });
        }

        return found;
    }

    /// <summary>Reads a subscription and how far it was read, or null when none has the id.</summary>
    internal static async Task<SubscriptionReader?> ReadReaderAsync(
        NpgsqlConnection connection,
        Guid id,
        CancellationToken ct)
    {
        await using var command = connection.Command(null,
            $"SELECT {PostgresSubscriptionRepository.Columns},last_read_at,last_read_tx::text,last_read_id FROM scfd.subscriptions WHERE id=@id", ("id", id));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return !await reader.ReadAsync(ct) ? null : new SubscriptionReader(
            PostgresSubscriptionRepository.ReadSubscription(reader),
            reader.IsDBNull(14) ? null : reader.GetFieldValue<DateTimeOffset>(14),
            ulong.Parse(reader.GetString(15), CultureInfo.InvariantCulture), reader.GetInt64(16));
    }

    /// <summary>Marks a log as read up to the position, which only moves forward; writes nothing on a locked row.</summary>
    /// <remarks>Stops at the log's last event, so a made-up cursor past the end hides no later one.</remarks>
    internal static async Task MarkReadAsync(
        NpgsqlConnection connection,
        Guid id,
        ulong transactionId,
        long rowId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            UPDATE scfd.subscriptions s
            SET last_read_at=GREATEST(s.last_read_at,@now),(last_read_tx,last_read_id)=(
                SELECT p.tx,p.id FROM (SELECT s.last_read_tx,s.last_read_id UNION ALL
                    (SELECT e.tx,e.id FROM scfd.subscription_event e WHERE e.subscription_id=s.id AND (e.tx,e.id)<=(CAST(@tx AS xid8),@row)
                     ORDER BY e.tx DESC,e.id DESC LIMIT 1)) p(tx,id)
                ORDER BY p.tx DESC,p.id DESC LIMIT 1)
            FROM (SELECT id FROM scfd.subscriptions WHERE id=@id FOR NO KEY UPDATE SKIP LOCKED) free
            WHERE s.id=free.id
            """, ("id", id), ("tx", transactionId.ToString(CultureInfo.InvariantCulture)), ("row", rowId), ("now", now));
        command.CommandTimeout = MarkTimeoutSeconds;
        await command.ExecuteNonQueryAsync(ct);
    }
}
