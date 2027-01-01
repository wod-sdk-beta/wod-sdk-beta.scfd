using System.Security.Cryptography;
using System.Text;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Accesses what resolution needs of a post, what an event's posts tell and the posts to resolve.</summary>
internal static partial class PostgresSubjectRepository
{
    /// <summary>Joins as <c>told</c> when a post told a text, as <c>earlier</c> the answer of its text before it.</summary>
    /// <remarks>Its columns are <see cref="ToldColumns"/>; a revision older than the text hashes counts for no text.</remarks>
    private static string BuildToldJoinSql(string postId, string contentHash)
    {
        return
            $"""
            -- A page tells a text when it changes to it. A post of several pages, or one that was ever merged, also changes its text when
            -- another page takes its turn: that repeats old words, so its text is told when it, or a post merged into it, first showed it.
            LEFT JOIN LATERAL (
                SELECT v.post_id,v.at,o.first_seen_at,o.base->'postedAt'->>'value' AS posted_at,
                    CASE WHEN EXISTS(SELECT 1 FROM scfd.post_extractions a WHERE a.post_id=v.post_id AND a.use_case='extract-event' AND a.status='done'
                        AND a.content_hash<>v.content_hash AND a.created_at<=v.at) THEN v.at END AS edited_at
                FROM (SELECT {postId} AS id UNION ALL SELECT m.loser_id FROM scfd.post_merges m WHERE m.survivor_id={postId} AND m.undone_at IS NULL) shower
                JOIN scfd.posts o ON o.id=shower.id
                JOIN scfd.post_revisions v ON v.post_id=shower.id
                WHERE v.content_hash={contentHash} AND v.updated_fields && ARRAY['title','text','{PostRevisionConstants.Created}']
                ORDER BY CASE WHEN (SELECT count(*) FROM scfd.post_links l WHERE l.post_id={postId})>1
                        OR EXISTS(SELECT 1 FROM scfd.post_merges m WHERE {postId} IN (m.survivor_id,m.loser_id)) THEN v.at END,
                    v.at DESC
                LIMIT 1) told ON true
            LEFT JOIN LATERAL (
                SELECT a.role,a.answer::text AS answer FROM scfd.post_extractions a
                WHERE a.post_id={postId} AND a.use_case='extract-event' AND a.status='done' AND a.content_hash<>{contentHash}
                    AND (told.post_id<>{postId} OR a.created_at<=told.at)
                ORDER BY a.created_at DESC LIMIT 1) earlier ON true
            """;
    }

    /// <summary>Tells whether an undone merge gave the post of a relation aliased <c>r</c> back since it was bound.</summary>
    private const string WasAwaySql = "EXISTS(SELECT 1 FROM scfd.post_merges m WHERE m.loser_id=r.post_id AND m.undone_at>r.updated_at)";

    /// <summary>Holds the columns <see cref="ReadTelling"/> reads, for a post aliased <c>p</c>.</summary>
    private const string ToldColumns = """
        COALESCE(told.first_seen_at,p.first_seen_at),CASE WHEN told.post_id IS NULL THEN p.base->'postedAt'->>'value' ELSE told.posted_at END,
        told.edited_at,earlier.role,earlier.answer
        """;

    /// <summary>Reads a post as resolution needs it, or null when it does not exist.</summary>
    internal static async Task<SubjectPost?> ReadPostAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid postId,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"""
            SELECT p.merged_into IS NULL AND p.purged_at IS NULL,{PostTagsContent.SqlHash("p.base")},p.first_seen_at,
                p.last_updated_at,p.base->'postedAt'->>'value',l.content_source_id,s.name,l.external_key,l.url,
                COALESCE(NULLIF(btrim(p.base->'author'->>'url'),''),NULLIF(btrim(p.base->'author'->>'handle'),''),
                    NULLIF(btrim(p.base->'author'->>'name'),'')),{ToldColumns}
            FROM scfd.posts p
            LEFT JOIN LATERAL (SELECT l.content_source_id,l.external_key,l.url FROM scfd.post_links l WHERE l.post_id=p.id
                ORDER BY COALESCE(l.id::text=COALESCE(p.field_prov->>'title',p.field_prov->>'text'),false) DESC,l.retired_at IS NULL DESC,l.first_seen_at,l.id
                LIMIT 1) l ON true
            LEFT JOIN scfd.content_sources s ON s.id=l.content_source_id
            {BuildToldJoinSql("p.id", PostTagsContent.SqlHash("p.base"))}
            WHERE p.id=@post
            """, ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        Guid? source = reader.IsDBNull(5) ? null : reader.GetGuid(5);
        string? author = reader.IsDBNull(9) ? null : reader.GetString(9);
        return new SubjectPost(postId, reader.GetFieldValue<byte[]>(1), reader.GetBoolean(0),
            reader.GetFieldValue<DateTimeOffset>(2), reader.GetFieldValue<DateTimeOffset>(3), reader.IsDBNull(4) ? null : reader.GetString(4),
            ReadTelling(reader, 10), source, reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8), source is { } id && author is not null ? ToAuthorKey(id, author) : null);
    }

    /// <summary>Hashes an author's url, handle or name on a source, so authors compare without being stored.</summary>
    internal static string ToAuthorKey(Guid contentSourceId, string author)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{contentSourceId:D}\u001f{author.Trim().ToLowerInvariant()}")))[..32];
    }

    /// <summary>Reads the done extraction answers for a post's content, event first.</summary>
    internal static async Task<List<SubjectAnswer>> ReadAnswersAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        Guid postId,
        byte[] contentHash,
        CancellationToken ct)
    {
        var answers = new List<SubjectAnswer>();
        await using var command = connection.Command(transaction, """
            SELECT use_case,role,answer::text,updated_at FROM scfd.post_extractions
            WHERE post_id=@post AND content_hash=@hash AND status='done' ORDER BY use_case
            """, ("post", postId), ("hash", contentHash));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            answers.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetFieldValue<DateTimeOffset>(3)));

        return answers;
    }

    /// <summary>Whether a post has a done answer of some use cases, about its present text or an older one.</summary>
    /// <remarks>Every binding and flag comes from one, also those of a resolution that has not committed yet.</remarks>
    internal static async Task<bool> HasAnswerAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        string[] useCases,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.post_extractions WHERE post_id=@post AND use_case=ANY(@useCases) AND status='done' LIMIT 1",
            ct, ("post", postId), ("useCases", useCases)) is not null;
    }

    /// <summary>Reads what an event's live posts state.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The caller's transaction.</param>
    /// <param name="subjectId">The event.</param>
    /// <param name="exceptPostId">A post to leave out, if any.</param>
    /// <param name="ct">The token that cancels the read.</param>
    internal static async Task<List<EventStatement>> ReadStatementsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid subjectId,
        Guid? exceptPostId,
        CancellationToken ct)
    {
        var statements = new List<EventStatement>();
        await using var command = connection.Command(transaction, $"""
            SELECT r.post_id,r.occurrence_id,COALESCE(x.role,r.role_type),x.answer::text,p.first_seen_at,p.base->'postedAt'->>'value',
                {WasAwaySql},{ToldColumns}
            FROM scfd.subject_relations r
            JOIN scfd.posts p ON p.id=r.post_id AND p.merged_into IS NULL AND p.purged_at IS NULL
            LEFT JOIN scfd.post_extractions x ON x.post_id=r.post_id AND x.content_hash=r.content_hash AND x.use_case=r.use_case AND x.status='done'
            {BuildToldJoinSql("r.post_id", "r.content_hash")}
            WHERE r.subject_id=@subject AND r.post_id IS DISTINCT FROM CAST(@except AS uuid)
            ORDER BY r.created_at,r.post_id
            """, ("subject", subjectId), ("except", exceptPostId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var (postId, telling) = (reader.GetGuid(0), ReadTelling(reader, 7));
            var (firstSeenAt, postedAt) = (reader.GetFieldValue<DateTimeOffset>(4), reader.IsDBNull(5) ? null : reader.GetString(5));
            statements.Add(EventStatement.Told(postId, reader.IsDBNull(1) ? null : reader.GetGuid(1), reader.GetString(2),
                    reader.IsDBNull(3) ? null : PostExtractionDefinitions.Parse<ExtractEventAnswer>(reader.GetString(3)), telling)
                .After(EventStatement.ToldEarlier(postId, null, telling, firstSeenAt, postedAt)) with { WasAway = reader.GetBoolean(6) });
        }

        return statements;
    }

    /// <summary>Reads <see cref="ToldColumns"/> from the column at <paramref name="start"/>.</summary>
    private static SubjectTelling ReadTelling(NpgsqlDataReader reader, int start)
    {
        return new(reader.GetFieldValue<DateTimeOffset>(start),
            reader.IsDBNull(start + 1) ? null : reader.GetString(start + 1), reader.IsDBNull(start + 2) ? null : reader.GetFieldValue<DateTimeOffset>(start + 2),
            reader.IsDBNull(start + 3) ? null : reader.GetString(start + 3), reader.IsDBNull(start + 4) ? null : reader.GetString(start + 4));
    }

    /// <summary>Queues a post's resolution inside the caller's transaction, if the content is still current.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The caller's transaction.</param>
    /// <param name="postId">The post.</param>
    /// <param name="contentHash">The hash of its title and text.</param>
    /// <param name="now">The queue time.</param>
    /// <param name="runId">The re-run that asks, if any; it re-arms the row, and the run's progress waits for it.</param>
    /// <param name="force">Whether to re-arm a waiting row of the same content; one a worker holds always is.</param>
    /// <param name="ct">The token that cancels the write.</param>
    /// <returns>The number of rows queued or re-armed.</returns>
    internal static Task<int> QueueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        byte[] contentHash,
        DateTimeOffset now,
        Guid? runId,
        bool force,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, $"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,run_id)
            SELECT p.id,@kind,@hash,@now,@now,CAST(@run AS uuid) FROM scfd.posts p
            WHERE p.id=@post AND p.merged_into IS NULL AND p.purged_at IS NULL AND {PostTagsContent.SqlHash("p.base")}=@hash
            ON CONFLICT (post_id,kind) DO UPDATE SET content_hash=EXCLUDED.content_hash,
                queued_at=GREATEST(EXCLUDED.queued_at,scfd.post_work.queued_at+interval '1 microsecond'),
                not_before=EXCLUDED.not_before,attempts=0,last_error=NULL,run_id=COALESCE(EXCLUDED.run_id,scfd.post_work.run_id)
            WHERE scfd.post_work.content_hash<>EXCLUDED.content_hash OR scfd.post_work.lease_owner IS NOT NULL OR CAST(@run AS uuid) IS NOT NULL OR @force
            """, ct, ("kind", SubjectConstants.WorkKind), ("hash", contentHash), ("now", now), ("post", postId),
            ("run", runId), ("force", force));
    }

    /// <summary>Queues posts with a done answer and no relation or flag; a waiting row is re-armed.</summary>
    internal static async Task<int> BackfillAsync(
        NpgsqlDataSource dataSource,
        DateTimeOffset? since,
        int limit,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        string hash = PostTagsContent.SqlHash("p.base");

        var unresolved = await connection.ReadAllAsync(null, $"""
            SELECT p.id,p.revision,{hash} FROM scfd.posts p
            JOIN scfd.post_extractions x ON x.post_id=p.id AND x.content_hash={hash} AND x.status='done'
            WHERE p.merged_into IS NULL AND p.purged_at IS NULL
              AND (CAST(@since AS timestamptz) IS NULL OR x.updated_at>=@since)
              AND NOT EXISTS(SELECT 1 FROM scfd.subject_relations r WHERE r.post_id=p.id AND r.content_hash=x.content_hash AND r.use_case=x.use_case)
              AND NOT EXISTS(SELECT 1 FROM scfd.subject_flags f WHERE f.post_id=p.id AND f.content_hash=x.content_hash AND f.use_case=x.use_case)
              AND NOT EXISTS(SELECT 1 FROM scfd.post_tags t WHERE t.post_id=p.id AND t.content_hash=x.content_hash AND t.status='done'
                  AND t.subject_type<>'event' AND x.use_case<>'extract-' || t.subject_type)
            GROUP BY p.id,{hash}
            ORDER BY max(x.updated_at) DESC,p.id LIMIT @limit
            """, reader => new MissingPostWork(reader.GetGuid(0), reader.GetInt32(1), SubjectConstants.WorkKind, reader.GetFieldValue<byte[]>(2)), ct,
            ("since", since), ("limit", limit));

        return await PostgresPostWorkRepository.QueueMissingAsync(connection, unresolved, now, ct);
    }
}
