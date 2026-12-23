using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Writes <c>scfd.post_revisions</c> in the transaction that creates a post or raises its revision.</summary>
/// <remarks>The updated field names come from PostgreSQL's jsonb comparison of the old and new <c>base</c>.</remarks>
internal static class PostRevisionLog
{
    /// <summary>Reads a post's stored base and revision before a write changes them.</summary>
    internal static async Task<(string Base, int Revision)?> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, CancellationToken ct)
    {
        await using var command = connection.Command(transaction,
            "SELECT base::text,revision FROM scfd.posts WHERE id=@post",
            ("post", postId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetString(0), reader.GetInt32(1)) : null;
    }

    /// <summary>Records the post's revision when it was created or rose above <paramref name="previous"/>.</summary>
    /// <remarks>The hashes tell which revisions hold one text and one price, as <c>101</c> filled them.</remarks>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The write's transaction.</param>
    /// <param name="postId">The post.</param>
    /// <param name="previous">The base and revision before the write; null for a post the write created.</param>
    /// <param name="now">The write's time.</param>
    /// <param name="ct">The token that cancels the call.</param>
    internal static Task<int> RecordAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        (string Base, int Revision)? previous, DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, $"""
            INSERT INTO scfd.post_revisions(post_id,revision,at,updated_fields,content_hash,prices_hash)
            SELECT p.id,p.revision,@now,
                CASE WHEN @created THEN ARRAY[CAST(@createdName AS text)] ELSE ARRAY(
                    SELECT COALESCE(n.key,o.key) FROM jsonb_each(p.base) n
                    FULL JOIN jsonb_each(CAST(@old AS jsonb)) o ON o.key=n.key
                    WHERE NOT (COALESCE(n.key,o.key) = ANY(@ignored))
                      AND COALESCE(n.value,'null'::jsonb) IS DISTINCT FROM COALESCE(o.value,'null'::jsonb)
                    ORDER BY 1) END,
                {PostTagsContent.SqlHash("p.base")},sha256(convert_to(COALESCE(NULLIF(p.base->'prices','null'::jsonb)::text,''),'UTF8'))
            FROM scfd.posts p
            WHERE p.id=@post AND (@created OR p.revision>@revision)
            ON CONFLICT (post_id,revision) DO NOTHING
            """, ct, ("now", now), ("created", previous is null), ("createdName", PostRevisionConstants.Created),
            ("old", previous?.Base ?? "{}"), ("ignored", PostRevisionConstants.IgnoredFields.ToArray()),
            ("post", postId), ("revision", previous?.Revision ?? 0));
}
