using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Represents one claimed <c>scfd.post_work</c> row; its lease owner and queue time fence its settle.</summary>
internal sealed record PostWorkClaim(
    Guid PostId,
    string Kind,
    byte[] ContentHash,
    int Attempts,
    string Owner,
    DateTimeOffset QueuedAt,
    Guid? RunId,
    bool IsExplicit);

/// <summary>Represents work a scan found missing: the kind, and the post's revision and content at the scan.</summary>
internal sealed record MissingPostWork(
    Guid PostId,
    int Revision,
    string Kind,
    byte[] ContentHash);

/// <summary>Accesses the post work queue of every kind: claims, leases and settled items.</summary>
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

    /// <summary>The most rows one transaction queues, so a post write never waits long behind a backfill.</summary>
    private const int QueueChunk = 1000;

    /// <summary>The attempt from which a failing tags or extraction row is parked until it is queued again.</summary>
    private const int ParkingAttempts = 12;

    /// <summary>The most attempts an uncharged failure leaves, so an outage brings no row near its parking.</summary>
    private const int UnchargedAttempts = ParkingAttempts / 2;

    /// <summary>The condition, over a <c>scfd.post_work</c> row, of a parked one, never due until queued anew.</summary>
    internal const string ParkedSql = "not_before='infinity'";

    /// <summary>Selects <c>{name}_parked</c> and <c>{name}_failures</c> of the joined work row, which may be absent.</summary>
    internal static string BuildFailureColumnsSql(string row, string name)
    {
        return $"COALESCE({row}.{ParkedSql},false) AS {name}_parked,CASE WHEN {row}.last_error IS NULL THEN 0 ELSE {row}.attempts END AS {name}_failures";
    }

    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromDays(1);

    // The host could not ask, or reached no provider: nothing was charged, so such a row keeps retrying.
    private static readonly HashSet<string> UnchargedErrors = [.. new[]
    {
        AiFailureReasonType.AiUnavailable, AiFailureReasonType.NoModel, AiFailureReasonType.BudgetExhausted,
        AiFailureReasonType.UseCaseMissing, AiFailureReasonType.UseCaseIncompatible, AiFailureReasonType.PromptUnavailable,
        AiFailureReasonType.NotConfigured, AiFailureReasonType.Unauthorized, AiFailureReasonType.RateLimited,
        AiFailureReasonType.Network, AiFailureReasonType.ProviderUnavailable,
    }.Select(AiFailureReasons.Text)];

    /// <summary>Returns the wait after an attempt that failed: the base delay times the attempts, a day at most.</summary>
    internal static TimeSpan ToRetryDelay(int attempts, TimeSpan retryDelay)
    {
        return retryDelay >= MaxRetryDelay / Math.Max(1, attempts) ? MaxRetryDelay : retryDelay * Math.Max(1, attempts);
    }

    /// <summary>Queues what a scan found missing, in chunks, each in a transaction under the posts lock.</summary>
    /// <remarks>A post with another text since the scan was queued by that write, and stays as it queued it.</remarks>
    /// <param name="connection">The open connection.</param>
    /// <param name="missing">What the scan found.</param>
    /// <param name="now">The time to stamp.</param>
    /// <param name="ct">A token to cancel the operation.</param>
    /// <returns>The number of rows queued; a row a worker holds stays as it is and is not counted.</returns>
    internal static async Task<int> QueueMissingAsync(
        NpgsqlConnection connection,
        IReadOnlyList<MissingPostWork> missing,
        DateTimeOffset now,
        CancellationToken ct)
    {
        int queued = 0;
        foreach (var chunk in missing.Chunk(QueueChunk))
        {
            await using var transaction = await connection.BeginTransactionAsync(ct);
            await connection.LockPostsAsync(transaction, ct);
            queued += await connection.ExecuteAsync(transaction, $"""
                INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before)
                SELECT p.id,m.kind,m.hash,@now,@now FROM unnest(@posts,@revisions,@kinds,@hashes) AS m(post_id,revision,kind,hash)
                JOIN scfd.posts p ON p.id=m.post_id AND (p.revision=m.revision OR {PostTagsContent.SqlHash("p.base")}=m.hash)
                WHERE p.merged_into IS NULL AND p.purged_at IS NULL
                  AND NOT EXISTS(SELECT 1 FROM scfd.post_tags t WHERE m.kind='{PostTagsConstants.WorkKind}' AND t.post_id=p.id AND t.content_hash=m.hash AND t.status='done')
                  AND NOT EXISTS(SELECT 1 FROM scfd.post_extractions e WHERE e.post_id=p.id AND e.content_hash=m.hash AND e.use_case=m.kind AND e.status='done')
                ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,queued_at=EXCLUDED.queued_at,
                    not_before=EXCLUDED.not_before,attempts=0,last_error=NULL
                WHERE scfd.post_work.lease_owner IS NULL
                """, ct, ("posts", chunk.Select(work => work.PostId).ToArray()), ("revisions", chunk.Select(work => work.Revision).ToArray()),
                ("kinds", chunk.Select(work => work.Kind).ToArray()), ("hashes", chunk.Select(work => work.ContentHash).ToArray()), ("now", now));
            await transaction.CommitAsync(ct);
        }

        return queued;
    }

    /// <summary>Claims up to <paramref name="batch"/> due rows of the kinds under a lease, counting the attempt.</summary>
    internal static async Task<IReadOnlyList<PostWorkClaim>> ClaimAsync(
        NpgsqlDataSource dataSource,
        IReadOnlyList<string> kinds,
        string owner,
        DateTimeOffset now,
        TimeSpan lease,
        int batch,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);

        return await connection.ReadAllAsync(null, ClaimSql, reader => new PostWorkClaim(reader.GetGuid(0), reader.GetString(1), reader.GetFieldValue<byte[]>(2), reader.GetInt32(3), owner,
                reader.GetFieldValue<DateTimeOffset>(4), reader.IsDBNull(5) ? null : reader.GetGuid(5), reader.GetBoolean(6)), ct, ("owner", owner), ("until", now + lease), ("kinds", kinds.ToArray()), ("now", now), ("batch", batch));
    }

    /// <summary>Extends a claim's lease; false when another worker took the row or it was queued again.</summary>
    /// <remarks>A row queued again is released, so its new content waits for no lease.</remarks>
    internal static async Task<bool> RenewAsync(
        NpgsqlDataSource dataSource,
        PostWorkClaim claim,
        DateTimeOffset until,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);

        return await connection.ScalarAsync(null, """
            UPDATE scfd.post_work SET lease_owner=CASE WHEN queued_at=@queued THEN lease_owner END,
                lease_until=CASE WHEN queued_at=@queued THEN CAST(@until AS timestamptz) END
            WHERE post_id=@post AND kind=@kind AND lease_owner=@owner RETURNING queued_at=@queued
            """, ct, ("post", claim.PostId), ("kind", claim.Kind), ("owner", claim.Owner), ("queued", claim.QueuedAt), ("until", until)) is true;
    }

    /// <summary>Locks a post's row until the transaction ends; whatever queues the row again waits for it.</summary>
    internal static Task<int> LockAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostWorkClaim claim,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, "SELECT 1 FROM scfd.post_work WHERE post_id=@post AND kind=@kind FOR UPDATE", ct,
            ("post", claim.PostId), ("kind", claim.Kind));
    }

    /// <summary>Reads when an operator asked for a claimed row: its re-run's start, else its tags' time.</summary>
    /// <remarks>The row's own queue time moves with every text change, so it never tells when the request came.</remarks>
    internal static async Task<DateTimeOffset> ReadRequestedAtAsync(
        NpgsqlDataSource dataSource,
        PostWorkClaim claim,
        CancellationToken ct)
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
    internal static async Task SettleAsync(
        NpgsqlDataSource dataSource,
        PostWorkClaim claim,
        DateTimeOffset? retryAt,
        string? error,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await SettleAsync(connection, null, claim, retryAt, error, ct);
    }

    /// <summary>Settles a claimed row inside the write that stores its answer.</summary>
    /// <remarks>A parked row is never due again; it keeps its error until something queues it anew.</remarks>
    internal static Task<int> SettleAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        PostWorkClaim claim,
        DateTimeOffset? retryAt,
        string? error,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            DELETE FROM scfd.post_work WHERE post_id=@post AND kind=@kind AND lease_owner=@owner AND queued_at=@queued
                AND CAST(@retry AS timestamptz) IS NULL;
            UPDATE scfd.post_work SET not_before=CASE WHEN @park THEN 'infinity' ELSE CAST(@retry AS timestamptz) END,last_error=@error,
                attempts=CASE WHEN @uncharged THEN LEAST(attempts,@held) ELSE attempts END
            WHERE post_id=@post AND kind=@kind AND lease_owner=@owner AND queued_at=@queued;
            UPDATE scfd.post_work SET lease_owner=NULL,lease_until=NULL WHERE post_id=@post AND kind=@kind AND lease_owner=@owner
            """, ct, ("post", claim.PostId), ("kind", claim.Kind), ("owner", claim.Owner), ("queued", claim.QueuedAt), ("retry", retryAt),
            ("error", error), ("park", IsCharged(claim, error) == true && claim.Attempts >= ParkingAttempts),
            ("uncharged", IsCharged(claim, error) == false), ("held", UnchargedAttempts));
    }

    /// <summary>Whether a tags or extraction claim failed in a way that may be charged; null for another end.</summary>
    private static bool? IsCharged(PostWorkClaim claim, string? error)
    {
        return error is null || claim.Kind == SubjectConstants.WorkKind ? null : !UnchargedErrors.Contains(error);
    }

    /// <summary>Settles the waiting row of an operator's direct call, by content; a row a worker holds stays.</summary>
    /// <remarks>A row queued after <paramref name="readAt"/> stays as it is; a failure leaves a parked one parked.</remarks>
    internal static Task<int> SettleUnclaimedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        string kind,
        byte[] contentHash,
        DateTimeOffset readAt,
        DateTimeOffset? retryAt,
        string? error,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, $"""
            DELETE FROM scfd.post_work WHERE post_id=@post AND kind=@kind AND content_hash=@hash AND queued_at<=@read
                AND (lease_until IS NULL OR lease_until<@read) AND CAST(@retry AS timestamptz) IS NULL;
            UPDATE scfd.post_work SET not_before=CASE WHEN {ParkedSql} THEN not_before ELSE CAST(@retry AS timestamptz) END,
                last_error=@error,lease_owner=NULL,lease_until=NULL
            WHERE post_id=@post AND kind=@kind AND content_hash=@hash AND queued_at<=@read
                AND (lease_until IS NULL OR lease_until<@read)
            """, ct, ("post", postId), ("kind", kind), ("hash", contentHash), ("read", readAt), ("retry", retryAt), ("error", error));
    }
}
