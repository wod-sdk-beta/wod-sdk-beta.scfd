using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Accesses duplicate posts: copies, references, merges and pairs kept apart.</summary>
internal static class PostgresPostDuplicateRepository
{
    /// <summary>Deletes the link's duplicate rows, as a copy or a reference; returns the copies deleted.</summary>
    internal static async Task<List<Guid>> DeleteForLinkAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(transaction, """
            DELETE FROM scfd.post_duplicates
            WHERE (link_id=@link OR reference_link_id=@link)
            RETURNING link_id
            """, reader => reader.GetGuid(0), ct, ("link", linkId));
    }

    /// <summary>Records the link as a copy of the reference link.</summary>
    internal static Task<int> InsertAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        Guid referenceLinkId,
        PostDuplicateMatchType match,
        float score,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.post_duplicates (link_id,reference_link_id,match,similarity,matched_at)
            VALUES (@link,@reference,@match,@score,@now)
            """, ct, ("link", linkId), ("reference", referenceLinkId),
            ("match", SnakeCaseEnum<PostDuplicateMatchType>.ToText(match)), ("score", score), ("now", now));
    }

    /// <summary>Reads the link's reading (its fields) when the link is live and primary, alternate or a copy.</summary>
    internal static async Task<string?> ReadReadingAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        CancellationToken ct)
    {
        await using var read = connection.Command(transaction, """
            SELECT r.fields::text
            FROM scfd.post_links l JOIN scfd.link_readings r ON r.link_id=l.id
            WHERE l.id=@link AND l.role_type IN ('primary','alternate','copy') AND l.retired_at IS NULL
            """, ("link", linkId));

        return await read.ExecuteScalarAsync(ct) as string;
    }

    /// <summary>Reads the link's candidates, best first: equal projection hash, similar text, given links.</summary>
    internal static Task<List<DuplicateCandidateModel>> ReadCandidatesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid linkId,
        Guid[] givenLinkIds,
        string textPrefix,
        bool isTextSearched,
        float similarityFloor,
        int limit,
        CancellationToken ct)
    {
        return connection.ReadAllAsync(transaction, """
            WITH incoming AS MATERIALIZED (
                SELECT l.id,l.url_key,l.post_id,l.latest_content_hash,r.match_key
                FROM scfd.post_links l JOIN scfd.link_readings r ON r.link_id=l.id WHERE l.id=@link
            ), text_matches AS MATERIALIZED (
                SELECT l.id,max(similarity(t.match_text,@text)) AS score
                FROM incoming a JOIN scfd.link_readings r ON r.match_key=a.match_key
                JOIN scfd.post_links l ON l.id=r.link_id JOIN scfd.post_texts t ON t.post_id=l.post_id
                WHERE @searched AND l.retired_at IS NULL AND l.role_type IN ('primary','alternate','copy')
                GROUP BY l.id HAVING max(similarity(t.match_text,@text))>=@floor
            ), candidate_ids AS (
                SELECT l.id FROM incoming a JOIN scfd.post_links l
                  ON l.latest_content_hash=a.latest_content_hash
                WHERE l.retired_at IS NULL AND l.role_type IN ('primary','alternate','copy')
                UNION
                SELECT id FROM text_matches
                UNION
                SELECT l.id FROM scfd.post_links l
                WHERE l.id=ANY(@given) AND l.retired_at IS NULL AND l.role_type IN ('primary','alternate','copy')
            )
            SELECT l.id,r.fields::text,l.latest_content_hash=a.latest_content_hash
            FROM incoming a CROSS JOIN candidate_ids c
            JOIN scfd.post_links l ON l.id=c.id
            JOIN scfd.posts p ON p.id=l.post_id
            JOIN scfd.link_readings r ON r.link_id=l.id
            LEFT JOIN text_matches t ON t.id=l.id
            WHERE l.url_key<>a.url_key
              AND NOT EXISTS (SELECT 1 FROM scfd.post_duplicates d WHERE d.reference_link_id=a.id)
              AND p.merged_into IS NULL AND p.purged_at IS NULL AND l.latest_content_hash IS NOT NULL
              AND NOT EXISTS (SELECT 1 FROM scfd.post_duplicates d WHERE d.link_id=l.id)
              AND NOT EXISTS (SELECT 1 FROM scfd.post_keep_apart ka WHERE ka.left_post_id=LEAST(a.post_id,p.id) AND ka.right_post_id=GREATEST(a.post_id,p.id))
            ORDER BY (l.latest_content_hash=a.latest_content_hash) DESC,t.score DESC NULLS LAST,l.first_seen_at,l.id
            LIMIT @limit
            """, reader => new DuplicateCandidateModel
            {
                LinkId = reader.GetGuid(0), Envelope = StoreJson.Read(reader, 1, PostgresPostRepository.GetEmptyEnvelope()),
                IsExactProjection = reader.GetBoolean(2),
            }, ct, ("link", linkId), ("given", givenLinkIds), ("text", textPrefix), ("searched", isTextSearched), ("floor", similarityFloor), ("limit", limit));
    }

    /// <summary>Reads whether any of the posts is in a merge that was not undone.</summary>
    internal static async Task<bool> HasOpenMergeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid[] postIds,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.post_merges WHERE undone_at IS NULL
            AND (survivor_id=ANY(@posts) OR loser_id=ANY(@posts)) LIMIT 1
            """, ct, ("posts", postIds)) is not null;
    }

    /// <summary>Merges the loser's links into the survivor, marks it merged and drops their keep-apart pair.</summary>
    internal static Task<int> MergeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid mergeId,
        Guid survivorId,
        Guid loserId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.post_merges(id,survivor_id,loser_id,link_ids,created_at)
            SELECT @merge,@survivor,@loser,array_agg(id),@now FROM scfd.post_links WHERE post_id=@loser;
            UPDATE scfd.post_links SET post_id=@survivor WHERE post_id=@loser;
            UPDATE scfd.posts SET merged_into=@survivor,revision=revision+1,last_updated_at=@now WHERE id=@loser;
            DELETE FROM scfd.post_keep_apart WHERE left_post_id=LEAST(@survivor,@loser) AND right_post_id=GREATEST(@survivor,@loser)
            """, ct, ("merge", mergeId), ("survivor", survivorId), ("loser", loserId), ("now", now));
    }

    /// <summary>Reads a merge.</summary>
    internal static async Task<PostMergeLinksModel?> ReadMergeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid mergeId,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction,
            "SELECT survivor_id,loser_id,link_ids,undone_at IS NOT NULL FROM scfd.post_merges WHERE id=@id",
            ("id", mergeId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct)
            ? new PostMergeLinksModel
            {
                SurvivorId = reader.GetGuid(0), LoserId = reader.GetGuid(1), LinkIds = reader.GetFieldValue<Guid[]>(2), IsUndone = reader.GetBoolean(3),
            }
            : null;
    }

    /// <summary>Returns the merged links to the loser, marks the merge undone and keeps the two posts apart.</summary>
    internal static Task<int> UnmergeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid mergeId,
        Guid survivorId,
        Guid loserId,
        Guid[] linkIds,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction, """
            UPDATE scfd.post_links SET post_id=@loser WHERE id=ANY(@links);
            UPDATE scfd.posts SET merged_into=NULL WHERE id=@loser;
            UPDATE scfd.post_merges SET undone_at=@now WHERE id=@merge;
            INSERT INTO scfd.post_keep_apart(left_post_id,right_post_id,created_at)
            VALUES(LEAST(@survivor,@loser),GREATEST(@survivor,@loser),@now) ON CONFLICT DO NOTHING
            """, ct, ("loser", loserId), ("links", linkIds), ("now", now), ("merge", mergeId), ("survivor", survivorId));
    }

    /// <summary>Reads the duplicate reference at <paramref name="start"/>, or null when the link has none.</summary>
    internal static PostDuplicateModel? ReadDuplicate(NpgsqlDataReader reader, int start)
    {
        return reader.IsDBNull(start) ? null
            : new(reader.GetGuid(start), reader.GetGuid(start + 1), reader.GetString(start + 2),
                SnakeCaseEnum<PostDuplicateMatchType>.Parse(reader.GetString(start + 3)), reader.GetFloat(start + 4));
    }
}
