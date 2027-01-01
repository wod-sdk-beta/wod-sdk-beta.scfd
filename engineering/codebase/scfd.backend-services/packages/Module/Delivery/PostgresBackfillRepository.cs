using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Accesses the backfill events a new subscription prepares.</summary>
/// <remarks>They are read and rendered before the posts lock, so under it one statement copies them to the log.</remarks>
internal static class PostgresBackfillRepository
{
    private static readonly string PostOff = CatalogGate.PostOff.Replace("@post", "prepared.post_id", StringComparison.Ordinal);

    /// <summary>Creates the empty table, in place of one the session still has.</summary>
    internal static Task<int> CreateAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        return connection.ExecuteAsync(null, """
            DROP TABLE IF EXISTS pg_temp.prepared_backfill;
            CREATE TEMP TABLE prepared_backfill(post_id uuid PRIMARY KEY,revision integer NOT NULL,item_id text NOT NULL,payload jsonb NOT NULL,matched jsonb)
            """, ct);
    }

    /// <summary>Prepares events of posts, each in place of the one prepared for an earlier revision.</summary>
    internal static async Task SetRangeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        IReadOnlyList<DeliveryBackfillEvent> events,
        CancellationToken ct)
    {
        if (events.Count == 0) return;

        await connection.ExecuteAsync(transaction, """
            INSERT INTO pg_temp.prepared_backfill(post_id,revision,item_id,payload,matched)
            SELECT e.post_id,e.revision,e.item_id,CAST(e.payload AS jsonb),CAST(e.matched AS jsonb)
            FROM unnest(CAST(@posts AS uuid[]),CAST(@revisions AS integer[]),CAST(@items AS text[]),CAST(@payloads AS text[]),CAST(@matched AS text[]))
                e(post_id,revision,item_id,payload,matched)
            ON CONFLICT(post_id) DO UPDATE SET revision=EXCLUDED.revision,item_id=EXCLUDED.item_id,payload=EXCLUDED.payload,matched=EXCLUDED.matched
            """, ct, ("posts", events.Select(item => item.Post.Id).ToArray()), ("revisions", events.Select(item => item.Post.Revision).ToArray()),
            ("items", events.Select(item => PostgresSubscriptionRepository.ToItemId(item.Post, item.Type, item.ItemSuffix)).ToArray()),
            ("payloads", events.Select(item => StoreJson.Write(item.Post)).ToArray()), ("matched", events.Select(item => item.Matched).ToArray()));
    }

    /// <summary>Copies the prepared events of the posts to a new subscription's log, in the order given.</summary>
    /// <param name="connection">The connection that prepared them.</param>
    /// <param name="transaction">The transaction that holds the posts lock.</param>
    /// <param name="subscriptionId">The subscription whose log takes the events.</param>
    /// <param name="postIds">The posts whose events to write.</param>
    /// <param name="at">The time the events are stamped with.</param>
    /// <param name="ct">Cancels the write; no command timeout does, for the backfill has no size limit.</param>
    /// <returns>The number of events written; a post the catalog turned off gets none.</returns>
    internal static async Task<int> AppendRangeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subscriptionId,
        IReadOnlyList<Guid> postIds,
        DateTimeOffset at,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"""
            INSERT INTO scfd.subscription_event(subscription_id,event_id,item_id,type,post_id,post_key,revision,reason,occurred_at,payload,matched)
            SELECT @subscription,uuidv7(),prepared.item_id,@type,prepared.post_id,replace(prepared.post_id::text,'-',''),prepared.revision,'backfill',@at,
                prepared.payload,prepared.matched
            FROM unnest(CAST(@posts AS uuid[])) WITH ORDINALITY wanted(post_id,position)
            JOIN pg_temp.prepared_backfill prepared ON prepared.post_id=wanted.post_id
            WHERE NOT {PostOff}
            ORDER BY wanted.position
            """, ("subscription", subscriptionId), ("type", DeliveryEventType.PostNew.ToText()), ("at", at), ("posts", postIds.ToArray()));
        command.CommandTimeout = 0;

        return await command.ExecuteNonQueryAsync(ct);
    }
}
