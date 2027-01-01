using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Accesses processing results and the saved readings still due one.</summary>
internal static class PostgresProcessingRepository
{
    internal const string Step = "process";

    /// <summary>Holds how long a reading without a result waits before it is asked about again.</summary>
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

    // Each in-scope link's current reading with no result under the stage's key, or a due retryable one that no
    // run of an active pipeline holds and no worker processes.
    private const string DueReadings = """
        FROM scfd.post_links link
        JOIN scfd.link_readings reading ON reading.link_id=link.id
        JOIN scfd.posts post ON post.id=link.post_id
        JOIN scfd.captures capture ON capture.captured_at=reading.captured_at AND capture.id=reading.capture_id
        LEFT JOIN scfd.runs origin ON origin.id=capture.run_id
        LEFT JOIN scfd.processing_results result ON result.capture_id=reading.capture_id AND result.processor=@processor
        WHERE link.content_source_id=@source AND link.retired_at IS NULL AND post.purged_at IS NULL
          AND (@whole OR origin.pipeline_id=@pipeline OR link.url=@url OR EXISTS (
            SELECT 1 FROM scfd.discoveries d JOIN scfd.discovery_scopes s ON s.discovery_id=d.id
            WHERE d.link_id=link.id AND s.pipeline_id=@pipeline))
          AND (@title::text IS NULL OR strpos(lower(COALESCE(reading.title,'')),lower(@title::text))>0)
          AND (@since::timestamptz IS NULL OR post.published_at>=@since)
          AND (result.capture_id IS NULL OR (result.result IS NULL AND result.next_ready_at<=@now AND NOT EXISTS (
            SELECT 1 FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id
            WHERE r.id=result.run_id AND r.status IN ('queued','running','paused') AND (p.status='active' OR EXISTS (
              SELECT 1 FROM scfd.work_item w WHERE w.run_id=r.id AND w.state='running' AND w.lease_until>@now
                AND w.target=reading.capture_id::text)))))
        """;

    /// <summary>Reads whether <see cref="SeedAsync"/> would find at least one reading to process now.</summary>
    internal static async Task<bool> HasAnyDueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PipelineModel pipeline,
        ContentSourceModel source,
        PipelineStageOptions stage,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, $"SELECT 1 {DueReadings} LIMIT 1",
            BuildDueParameters(pipeline, source, stage, now));

        return await command.ExecuteScalarAsync(ct) is not null;
    }

    private static (string Name, object? Value)[] BuildDueParameters(
        PipelineModel pipeline,
        ContentSourceModel source,
        PipelineStageOptions stage,
        DateTimeOffset now) =>
    [
        ("processor", CaptureProcessors.ResultKey(stage)), ("source", source.Id),
        ("whole", pipeline.ScopeKey == "*"), ("pipeline", pipeline.Id), ("url", pipeline.Scope.Url),
        ("title", string.IsNullOrWhiteSpace(stage.TitleContains) ? null : stage.TitleContains.Trim()),
        ("since", stage.PublishedSinceUtc?.ToUniversalTime()), ("now", now),
    ];

    internal static async Task SeedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        Guid run,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var stage = frozen.Stage!;
        var inputs = new List<(Guid Capture, Guid Link, string Url)>();
        string processor = CaptureProcessors.ResultKey(frozen.Stage);
        await using (var command = connection.Command(transaction,
            $"SELECT reading.capture_id,link.id,link.url {DueReadings} ORDER BY reading.captured_at,reading.capture_id LIMIT @batch",
            [.. BuildDueParameters(frozen.Pipeline, frozen.ContentSource, stage, now), ("batch", stage.BatchSize)]))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                inputs.Add((reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2)));
        }
        bool[] queued = await RunPlanner.EnqueueRangeAsync(connection, transaction, frozen, run, [.. inputs.Select(input => new StepTarget
        {
            StepKey = Step, Target = input.Capture.ToString("D"),
            Payload = JsonSerializer.SerializeToElement(new { captureId = input.Capture, linkId = input.Link, url = input.Url },
                JsonOptionsConstants.Default),
        })], now, ct);
        var held = inputs.Where((_, index) => queued[index]).ToArray();
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.processing_results(capture_id,processor,link_id,run_id,next_ready_at)
            SELECT capture,@processor,link,@run,@now FROM unnest(@captures,@links) AS reading(capture,link)
            ON CONFLICT(capture_id,processor) DO UPDATE SET run_id=excluded.run_id WHERE scfd.processing_results.result IS NULL
            """, ct, ("captures", held.Select(input => input.Capture).ToArray()), ("links", held.Select(input => input.Link).ToArray()),
            ("processor", processor), ("run", run), ("now", now));
    }

    internal static async Task<bool> IsScheduledAsync(
        NpgsqlDataSource database,
        Guid runId,
        CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, "SELECT trigger_type='schedule' FROM scfd.runs WHERE id=@run", ("run", runId));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    internal static async Task<(Guid PostId, string Fields)?> ReadReadingAsync(
        NpgsqlDataSource database,
        FrozenRun frozen,
        StepItem item,
        Guid capture,
        Guid link,
        CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT link.post_id,reading.fields::text FROM scfd.link_readings reading
            JOIN scfd.post_links link ON link.id=reading.link_id
            JOIN scfd.posts post ON post.id=link.post_id AND post.purged_at IS NULL
            JOIN scfd.processing_results result ON result.capture_id=reading.capture_id AND result.link_id=reading.link_id
            WHERE reading.link_id=@link AND reading.capture_id=@capture
              AND link.retired_at IS NULL AND result.processor=@processor AND result.run_id=@run AND result.result IS NULL
            """, ("link", link), ("capture", capture),
            ("processor", CaptureProcessors.ResultKey(frozen.Stage)), ("run", item.RunId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetGuid(0), reader.GetString(1)) : null;
    }

    /// <summary>Reads a done result of the same link, key and <c>descriptionHash</c>; none without the store.</summary>
    /// <remarks>A processor returns it instead of a model call; the engine saves it under the new capture.</remarks>
    internal static async Task<JsonElement?> ReadReusableResultAsync(
        IServiceProvider services,
        CaptureProcessInput input,
        string processor,
        string descriptionHash,
        CancellationToken ct)
    {
        if (services.GetKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey) is not { } database)
            return null;

        string key = CaptureProcessors.ResultKey(new PipelineStageOptions
        {
            Processor = processor, Model = input.Model, PromptVersion = input.PromptVersion,
        });
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT result.result::text FROM scfd.captures capture
            JOIN scfd.processing_results result ON result.capture_id=capture.id AND result.processor=@processor
            WHERE capture.link_id=@link AND capture.id<>@capture
              AND result.link_id=@link AND result.result IS NOT NULL
              AND result.result->>'descriptionHash'=@hash
            ORDER BY result.processed_at DESC LIMIT 1
            """, ("processor", key), ("link", input.LinkId), ("capture", input.CaptureId), ("hash", descriptionHash));

        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? StoreJson.Deserialize<JsonElement>(reader, 0, JsonSerializerOptions.Default) : null;
    }

    internal static async Task<int> CompleteAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        StepItem item,
        JsonElement? output,
        DateTimeOffset now,
        CancellationToken ct,
        bool canRetry)
    {
        var (capture, link) = ReadInputIds(item);
        // Recheck after the model returns; a purge or retired link must not regain derived text.
        await using (var visibility = connection.Command(transaction, """
            SELECT 1 FROM scfd.post_links link
            JOIN scfd.posts post ON post.id=link.post_id
            WHERE link.id=@link AND link.retired_at IS NULL AND post.purged_at IS NULL
            FOR SHARE OF link,post
            """, ("link", link)))
            if (await visibility.ExecuteScalarAsync(ct) is null)
                return 0;

        return await connection.ExecuteAsync(transaction, """
            UPDATE scfd.processing_results SET result=@result::jsonb,
                processed_at=CASE WHEN @result::jsonb IS NULL THEN NULL ELSE @now END,
                next_ready_at=CASE WHEN @retryable THEN @retry ELSE 'infinity'::timestamptz END
            WHERE capture_id=@capture AND processor=@processor AND run_id=@run AND result IS NULL
            """, ct, ("result", StoredText.CleanJson(output)), ("now", now), ("retry", now + RetryDelay), ("retryable", canRetry),
            ("capture", capture), ("processor", CaptureProcessors.ResultKey(frozen.Stage)), ("run", item.RunId));
    }

    internal static (Guid Capture, Guid Link) ReadInputIds(StepItem item)
    {
        var payload = item.Payload!.Value;
        return (payload.GetProperty("captureId").GetGuid(), payload.GetProperty("linkId").GetGuid());
    }
}
