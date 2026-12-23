using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Represents one claimed <c>scfd.post_work</c> row; its lease owner and queue time fence its settle.</summary>
internal sealed record PostWorkClaim(Guid PostId, string Kind, byte[] ContentHash, int Attempts, string Owner, DateTimeOffset QueuedAt,
    Guid? RunId, bool IsExplicit);

/// <summary>Holds the claim, lease and settle SQL of <c>scfd.post_work</c> for every kind.</summary>
/// <remarks>A re-queue of a claimed row must move <c>queued_at</c> on, or its claim's settle removes it.</remarks>
internal static class PostgresPostWorkRepository
{
    /// <summary>Claims the oldest due rows; each kind is read by itself, in the order of <c>ix_post_work_due</c>.</summary>
    internal const string ClaimSql = """
        UPDATE scfd.post_work w SET lease_owner=@owner,lease_until=@until,attempts=w.attempts+1
        FROM (SELECT d.post_id,d.kind FROM unnest(CAST(@kinds AS text[])) k(kind) CROSS JOIN LATERAL (
                  SELECT post_id,kind,not_before FROM scfd.post_work
                  WHERE kind=k.kind AND not_before<=@now AND (lease_until IS NULL OR lease_until<@now)
                  ORDER BY not_before,post_id LIMIT @batch FOR UPDATE SKIP LOCKED) d
              ORDER BY d.not_before,d.post_id,d.kind LIMIT @batch) due
        WHERE w.post_id=due.post_id AND w.kind=due.kind
        RETURNING w.post_id,w.kind,w.content_hash,w.attempts,w.queued_at,w.run_id,w.is_explicit
        """;

    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromDays(1);

    /// <summary>Returns the wait after an attempt that failed: the base delay times the attempts, a day at most.</summary>
    internal static TimeSpan RetryDelayAfter(int attempts, TimeSpan retryDelay) =>
        retryDelay >= MaxRetryDelay / Math.Max(1, attempts) ? MaxRetryDelay : retryDelay * Math.Max(1, attempts);

    /// <summary>Claims up to <paramref name="batch"/> due rows of the kinds under a lease, counting the attempt.</summary>
    internal static async Task<IReadOnlyList<PostWorkClaim>> ClaimAsync(NpgsqlDataSource dataSource, IReadOnlyList<string> kinds, string owner,
        DateTimeOffset now, TimeSpan lease, int batch, CancellationToken ct)
    {
        var claims = new List<PostWorkClaim>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, ClaimSql, ("owner", owner), ("until", now + lease), ("kinds", kinds.ToArray()), ("now", now), ("batch", batch));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            claims.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetFieldValue<byte[]>(2), reader.GetInt32(3), owner,
                reader.GetFieldValue<DateTimeOffset>(4), reader.IsDBNull(5) ? null : reader.GetGuid(5), reader.GetBoolean(6)));

        return claims;
    }

    /// <summary>Extends a claim's lease; false when another worker took the row or it was queued again.</summary>
    /// <remarks>A row queued again is released, so its new content waits for no lease.</remarks>
    internal static async Task<bool> RenewAsync(NpgsqlDataSource dataSource, PostWorkClaim claim, DateTimeOffset until, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);

        return await connection.ScalarAsync(null, """
            UPDATE scfd.post_work SET lease_owner=CASE WHEN queued_at=@queued THEN lease_owner END,
                lease_until=CASE WHEN queued_at=@queued THEN CAST(@until AS timestamptz) END
            WHERE post_id=@post AND kind=@kind AND lease_owner=@owner RETURNING queued_at=@queued
            """, ct, ("post", claim.PostId), ("kind", claim.Kind), ("owner", claim.Owner), ("queued", claim.QueuedAt), ("until", until)) is true;
    }

    /// <summary>Reads when an operator asked for a claimed row: its re-run's start, else its tags' time.</summary>
    /// <remarks>The row's own queue time moves with every text change, so it never tells when the request came.</remarks>
    internal static async Task<DateTimeOffset> ReadRequestedAtAsync(NpgsqlDataSource dataSource, PostWorkClaim claim, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT COALESCE((SELECT created_at FROM scfd.processing_runs WHERE id=@run),
                (SELECT created_at FROM scfd.post_tags WHERE post_id=@post AND content_hash=@hash AND status='done'),@queued)
            """, ("run", claim.RunId), ("post", claim.PostId), ("hash", claim.ContentHash), ("queued", claim.QueuedAt));
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return reader.GetFieldValue<DateTimeOffset>(0);
    }

    /// <summary>Settles a claimed row while its claim holds: a retry time schedules it again, none removes it.</summary>
    internal static async Task SettleAsync(NpgsqlDataSource dataSource, PostWorkClaim claim, DateTimeOffset? retryAt, string? error,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await SettleAsync(connection, null, claim, retryAt, error, ct);
    }

    /// <summary>Settles a claimed row inside the write that stores its answer.</summary>
    internal static Task<int> SettleAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction, PostWorkClaim claim,
        DateTimeOffset? retryAt, string? error, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            DELETE FROM scfd.post_work WHERE post_id=@post AND kind=@kind AND lease_owner=@owner AND queued_at=@queued
                AND CAST(@retry AS timestamptz) IS NULL;
            UPDATE scfd.post_work SET not_before=@retry,last_error=@error
            WHERE post_id=@post AND kind=@kind AND lease_owner=@owner AND queued_at=@queued;
            UPDATE scfd.post_work SET lease_owner=NULL,lease_until=NULL WHERE post_id=@post AND kind=@kind AND lease_owner=@owner
            """, ct, ("post", claim.PostId), ("kind", claim.Kind), ("owner", claim.Owner), ("queued", claim.QueuedAt), ("retry", retryAt),
            ("error", error));

    /// <summary>Settles the waiting row of an operator's direct call, by content; a row a worker holds stays.</summary>
    internal static Task<int> SettleUnclaimedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, string kind,
        byte[] contentHash, DateTimeOffset now, DateTimeOffset? retryAt, string? error, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            DELETE FROM scfd.post_work WHERE post_id=@post AND kind=@kind AND content_hash=@hash
                AND (lease_until IS NULL OR lease_until<@now) AND CAST(@retry AS timestamptz) IS NULL;
            UPDATE scfd.post_work SET not_before=@retry,last_error=@error,lease_owner=NULL,lease_until=NULL
            WHERE post_id=@post AND kind=@kind AND content_hash=@hash AND (lease_until IS NULL OR lease_until<@now)
            """, ct, ("post", postId), ("kind", kind), ("hash", contentHash), ("now", now), ("retry", retryAt), ("error", error));
}
