using System.Text.Json;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Holds the read of a post's processor evidence: <c>scfd.processing_results</c> joined to the post's links, their runs and
/// readings. It spans the posts, processing and run groups, so no group's repository owns it.</summary>
internal static class PostgresPostProcessingReadRepository
{
    /// <summary>Reads whether the post exists and is not purged.</summary>
    internal static async Task<bool> IsPostPresentAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.posts WHERE id=@post AND purged_at IS NULL",
            ct, ("post", postId)) is not null;

    /// <summary>Reads the newest processor results of the post's live links, <paramref name="limit"/> at most, of one source or of all.</summary>
    internal static async Task<List<PostProcessingModel>> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, int limit,
        Guid? postSourceId, CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT result.capture_id,link.post_source_id,result.link_id,result.run_id,result.processor,
                   COALESCE(reading.capture_id=result.capture_id,false),result.processed_at,run.status,result.result::text,
                   result.result IS NULL AND result.next_ready_at='infinity'::timestamptz
            FROM scfd.processing_results result
            JOIN scfd.post_links link ON link.id=result.link_id
            JOIN scfd.runs run ON run.id=result.run_id
            LEFT JOIN scfd.link_readings reading ON reading.link_id=link.id
            WHERE link.post_id=@post AND link.retired_at IS NULL
              AND (@source::uuid IS NULL OR link.post_source_id=@source)
            ORDER BY COALESCE(result.processed_at,run.queued_at) DESC,result.capture_id,result.processor
            LIMIT @limit
            """, ("post", postId), ("limit", limit), ("source", postSourceId));
        var results = new List<PostProcessingModel>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            JsonElement? output = null;
            if (!reader.IsDBNull(8))
            {
                using var document = JsonDocument.Parse(reader.GetString(8));
                output = document.RootElement.Clone();
            }
            results.Add(new()
            {
                CaptureId = reader.GetGuid(0), PostSourceId = reader.GetGuid(1), LinkId = reader.GetGuid(2),
                RunId = reader.GetGuid(3), Processor = reader.GetString(4), IsCurrent = reader.GetBoolean(5),
                ProcessedAtUtc = reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTimeOffset>(6),
                RunStatus = SnakeCaseEnum<RunStatus>.Parse(reader.GetString(7)), Output = output, IsReviewRequired = reader.GetBoolean(9),
            });
        }

        return results;
    }
}
