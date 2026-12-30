using System.Data;
using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Holds the read of a post's processor evidence, which spans the posts, processing and run groups.</summary>
internal static class PostgresPostProcessingReadRepository
{
    /// <summary>Reads a post's processor evidence in one read-only snapshot, taking no posts or row lock.</summary>
    /// <param name="dataSource">The store.</param>
    /// <param name="postId">The post.</param>
    /// <param name="limit">The most results to read.</param>
    /// <param name="contentSourceId">The source to read, or null for all.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The newest results, or null when the post is absent or purged.</returns>
    internal static async Task<List<PostProcessingModel>?> ReadSnapshotAsync(
        NpgsqlDataSource dataSource,
        Guid postId,
        int limit,
        Guid? contentSourceId,
        CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await connection.ExecuteAsync(transaction, "SET TRANSACTION READ ONLY", ct);

        if (!await IsPostPresentAsync(connection, transaction, postId, ct))
            return null;

        var results = await ReadAsync(connection, transaction, postId, limit, contentSourceId, ct);

        await transaction.CommitAsync(ct);

        return results;
    }

    private static async Task<bool> IsPostPresentAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.posts WHERE id=@post AND purged_at IS NULL",
            ct, ("post", postId)) is not null;

    /// <summary>Reads the newest processor results of the post's live links, up to <paramref name="limit"/>.</summary>
    private static async Task<List<PostProcessingModel>> ReadAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        int limit,
        Guid? contentSourceId,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT result.capture_id,link.content_source_id,result.link_id,result.run_id,result.processor,
                   COALESCE(reading.capture_id=result.capture_id,false),result.processed_at,run.status,result.result::text,
                   result.result IS NULL AND result.next_ready_at='infinity'::timestamptz
            FROM scfd.processing_results result
            JOIN scfd.post_links link ON link.id=result.link_id
            JOIN scfd.runs run ON run.id=result.run_id
            LEFT JOIN scfd.link_readings reading ON reading.link_id=link.id
            WHERE link.post_id=@post AND link.retired_at IS NULL
              AND (@source::uuid IS NULL OR link.content_source_id=@source)
            ORDER BY COALESCE(result.processed_at,run.queued_at) DESC,result.capture_id,result.processor
            LIMIT @limit
            """, ("post", postId), ("limit", limit), ("source", contentSourceId));
        var results = new List<PostProcessingModel>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            JsonElement? output = reader.IsDBNull(8) ? null : StoreJson.Deserialize<JsonElement>(reader, 8, JsonSerializerOptions.Default);
            results.Add(new()
            {
                CaptureId = reader.GetGuid(0), ContentSourceId = reader.GetGuid(1), LinkId = reader.GetGuid(2),
                RunId = reader.GetGuid(3), Processor = reader.GetString(4), IsCurrent = reader.GetBoolean(5),
                ProcessedAtUtc = reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTimeOffset>(6),
                RunStatus = SnakeCaseEnum<RunStatus>.Parse(reader.GetString(7)), Output = output, IsReviewRequired = reader.GetBoolean(9),
            });
        }

        return results;
    }
}
