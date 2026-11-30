using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Claims and processes saved readings without consulting the marketplace.</summary>
internal static class ProcessingStore
{
    internal const string Step = "process";
    internal static IReadOnlyList<string> OperationKeys(ICaptureProcessor? processor) =>
        ["load-capture", "deserialize-capture",
            .. (processor?.OperationKeys is { Count: > 0 } keys ? keys : ["process-capture"]),
            "save-result"];

    // The current reading of each link in the pipeline's scope and the stage's filters that has no result under the stage's
    // key, or a retryable attempt whose wait is over and that no queued, running or paused run holds.
    private const string DueReadings = """
        FROM scfd.post_links link
        JOIN scfd.link_readings reading ON reading.link_id=link.id
        JOIN scfd.posts post ON post.id=link.post_id
        JOIN scfd.captures capture ON capture.captured_at=reading.captured_at AND capture.id=reading.capture_id
        LEFT JOIN scfd.runs origin ON origin.id=capture.run_id
        LEFT JOIN scfd.processing_results result ON result.capture_id=reading.capture_id AND result.processor=@processor
        WHERE link.container_id=@container AND link.source_id=@source AND link.retired_at IS NULL AND post.purged_at IS NULL
          AND (@whole OR origin.pipeline_id=@pipeline OR link.url=@url OR EXISTS (
            SELECT 1 FROM scfd.discoveries d JOIN scfd.discovery_scopes s ON s.discovery_id=d.id
            WHERE d.link_id=link.id AND s.pipeline_id=@pipeline))
          AND (@title::text IS NULL OR strpos(lower(COALESCE(reading.title,'')),lower(@title::text))>0)
          AND (@since::timestamptz IS NULL OR post.published_at>=@since)
          AND (result.capture_id IS NULL OR (result.result IS NULL AND result.next_ready_at<=@now AND NOT EXISTS (
            SELECT 1 FROM scfd.runs r WHERE r.id=result.run_id AND r.status IN ('queued','running','paused'))))
        """;

    /// <summary>Reads whether <see cref="SeedAsync"/> would find at least one reading to process now: its predicate with
    /// <c>LIMIT 1</c>.</summary>
    internal static async Task<bool> AnyDueAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PipelineModel pipeline,
        SourceModel source, PipelineStageOptions stage, DateTimeOffset now, CancellationToken ct)
    {
        await using var command = EngineSql.Command(connection, transaction, $"SELECT 1 {DueReadings} LIMIT 1",
            DueParameters(pipeline, source, stage, now));

        return await command.ExecuteScalarAsync(ct) is not null;
    }

    private static (string Name, object? Value)[] DueParameters(PipelineModel pipeline, SourceModel source, PipelineStageOptions stage,
        DateTimeOffset now) =>
    [
        ("processor", CaptureProcessors.ResultKey(stage)), ("container", pipeline.ContainerId), ("source", source.Id),
        ("whole", pipeline.ScopeKey == "*"), ("pipeline", pipeline.Id), ("url", pipeline.Scope.Url),
        ("title", string.IsNullOrWhiteSpace(stage.TitleContains) ? null : stage.TitleContains.Trim()),
        ("since", stage.PublishedSinceUtc?.ToUniversalTime()), ("now", now),
    ];

    internal static async Task SeedAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, FrozenRun frozen,
        Guid run, DateTimeOffset now, CancellationToken ct)
    {
        var stage = frozen.Stage!;
        var inputs = new List<(Guid Capture, Guid Link, string Url)>();
        string processor = CaptureProcessors.ResultKey(frozen.Stage);
        await using (var command = EngineSql.Command(connection, transaction,
            $"SELECT reading.capture_id,link.id,link.url {DueReadings} ORDER BY reading.captured_at,reading.capture_id LIMIT @batch",
            [.. DueParameters(frozen.Pipeline, frozen.Source, stage, now), ("batch", stage.BatchSize)]))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                inputs.Add((reader.GetGuid(0), reader.GetGuid(1), reader.GetString(2)));
        }
        foreach (var input in inputs)
        {
            var target = new StepTarget
            {
                StepKey = Step, Target = input.Capture.ToString("D"),
                Payload = JsonSerializer.SerializeToElement(new { captureId = input.Capture, linkId = input.Link, url = input.Url },
                    JsonOptionsConstants.Default),
            };

            if (await RunPlanner.EnqueueAsync(connection, transaction, frozen, run, target, now, ct) != RunPlanner.EnqueueResult.Enqueued)
                continue;

            await EngineSql.ExecuteAsync(connection, transaction, """
                INSERT INTO scfd.processing_results(capture_id,processor,container_id,link_id,run_id,next_ready_at)
                VALUES(@capture,@processor,@container,@link,@run,@now)
                ON CONFLICT(capture_id,processor) DO UPDATE SET run_id=excluded.run_id WHERE scfd.processing_results.result IS NULL
                """, ct, ("capture", input.Capture), ("processor", processor), ("container", frozen.Pipeline.ContainerId),
                ("link", input.Link), ("run", run), ("now", now));
        }
    }

    internal static async Task<CaptureProcessResult> ProcessAsync(NpgsqlDataSource database, IServiceProvider services,
        FrozenRun frozen, StepItem item, StepTrace trace, CancellationToken ct)
    {
        var processor = CaptureProcessors.Resolve(services, frozen.Stage);

        if (processor is null)
            return new(new StepResult { Outcome = FetchOutcome.CapabilityUnavailable, Message = "The capture processor is unavailable." });

        // Source opt-out applies to already queued work too; the frozen run is provenance, not current permission.
        var registry = services.GetRequiredService<IRegistrationBroker>();

        if (await registry.GetSourceAsync(frozen.Source.Id, ct) is not Result<SourceModel>.Success { Value: var source })
            return new(new StepResult { Outcome = FetchOutcome.CapabilityUnavailable, Message = "The source is unavailable." });

        // A manual source keeps a run started by hand, but no longer a scheduled one queued before the switch.
        bool automatic = source.ModelProcessing == ModelProcessingMode.Manual && await ScheduledAsync(database, item.RunId, ct);

        if (CaptureProcessors.Preflight(processor, source, frozen.Stage!, automatic) is { } error)
            return new(new StepResult { Outcome = FetchOutcome.CapabilityUnavailable, Message = error.Message });

        var (capture, link) = InputIds(item);
        var reading = await trace.RunAsync("load-capture", () => LoadReadingAsync(database, frozen, item, capture, link, ct),
            value => new(value is null ? "skipped" : "completed", Input: 1, Output: value is null ? 0 : 1,
                Message: value is null ? "The source has a newer capture." : null));

        if (reading is null)
            return new(new StepResult { Outcome = FetchOutcome.Gone, Message = "The source has a newer capture." });

        var saved = reading.Value;
        var envelope = await trace.RunAsync("deserialize-capture", () =>
            Task.FromResult(JsonSerializer.Deserialize<PostEnvelope>(saved.Fields, JsonOptionsConstants.Default) ?? throw new JsonException()),
            _ => new(Input: 1, Output: 1));
        var input = new CaptureProcessInput(item.ContainerId, source, saved.PostId, link, capture,
            envelope.Title, envelope.Text, envelope.Language, envelope.Extras, frozen.Stage?.Model, trace, frozen.Stage?.PromptVersion);

        return processor.OperationKeys.Count > 0
            ? await processor.ProcessAsync(input, ct)
            : await trace.RunAsync("process-capture", () => processor.ProcessAsync(input, ct),
                result => new(Input: 1, Output: result.Output is null ? 0 : 1));
    }

    private static async Task<bool> ScheduledAsync(NpgsqlDataSource database, Guid runId, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = EngineSql.Command(connection, null, "SELECT trigger='schedule' FROM scfd.runs WHERE id=@run", ("run", runId));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    private static async Task<(Guid PostId, string Fields)?> LoadReadingAsync(NpgsqlDataSource database, FrozenRun frozen,
        StepItem item, Guid capture, Guid link, CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = EngineSql.Command(connection, null, """
            SELECT link.post_id,reading.fields::text FROM scfd.link_readings reading
            JOIN scfd.post_links link ON link.container_id=reading.container_id AND link.id=reading.link_id
            JOIN scfd.posts post ON post.container_id=link.container_id AND post.id=link.post_id AND post.purged_at IS NULL
            JOIN scfd.processing_results result ON result.capture_id=reading.capture_id AND result.link_id=reading.link_id
            WHERE reading.container_id=@container AND reading.link_id=@link AND reading.capture_id=@capture
              AND link.retired_at IS NULL AND result.processor=@processor AND result.run_id=@run AND result.result IS NULL
            """, ("container", item.ContainerId), ("link", link), ("capture", capture),
            ("processor", CaptureProcessors.ResultKey(frozen.Stage)), ("run", item.RunId));
        await using var reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? (reader.GetGuid(0), reader.GetString(1)) : null;
    }

    /// <summary>Reads the done result of another capture of the same link, stored under the key the input's processor, model
    /// route and prompt version make, whose payload carries the same <c>descriptionHash</c>; none on a host without the store.</summary>
    /// <remarks>A processor returns it in place of a model call, and the engine saves it under the new capture as any answer.</remarks>
    internal static async Task<JsonElement?> FindReusableAsync(IServiceProvider services, CaptureProcessInput input, string processor,
        string descriptionHash, CancellationToken ct)
    {
        if (services.GetKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey) is not { } database)
            return null;

        string key = CaptureProcessors.ResultKey(new PipelineStageOptions
        {
            Processor = processor, Model = input.Model, PromptVersion = input.PromptVersion,
        });
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = EngineSql.Command(connection, null, """
            SELECT result.result::text FROM scfd.captures capture
            JOIN scfd.processing_results result ON result.capture_id=capture.id AND result.processor=@processor
            WHERE capture.link_id=@link AND capture.id<>@capture
              AND result.container_id=@container AND result.link_id=@link AND result.result IS NOT NULL
              AND result.result->>'descriptionHash'=@hash
            ORDER BY result.processed_at DESC LIMIT 1
            """, ("processor", key), ("link", input.LinkId), ("capture", input.CaptureId), ("container", input.ContainerId),
            ("hash", descriptionHash));

        if (await command.ExecuteScalarAsync(ct) is not string stored)
            return null;

        using var document = JsonDocument.Parse(stored);
        return document.RootElement.Clone();
    }

    internal static async Task<int> CompleteAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, FrozenRun frozen,
        StepItem item, JsonElement? output, DateTimeOffset now, CancellationToken ct, bool retryable)
    {
        var (capture, link) = InputIds(item);
        // Recheck after the model returns; a purge or retired link must not regain derived text.
        await using (var visibility = EngineSql.Command(connection, transaction, """
            SELECT 1 FROM scfd.post_links link
            JOIN scfd.posts post ON post.container_id=link.container_id AND post.id=link.post_id
            WHERE link.container_id=@container AND link.id=@link AND link.retired_at IS NULL AND post.purged_at IS NULL
            FOR SHARE OF link,post
            """, ("container", item.ContainerId), ("link", link)))
            if (await visibility.ExecuteScalarAsync(ct) is null)
                return 0;

        return await EngineSql.ExecuteAsync(connection, transaction, """
            UPDATE scfd.processing_results SET result=@result::jsonb,
                processed_at=CASE WHEN @result::jsonb IS NULL THEN NULL ELSE @now END,
                next_ready_at=CASE WHEN @retryable THEN @retry ELSE 'infinity'::timestamptz END
            WHERE capture_id=@capture AND processor=@processor AND run_id=@run AND result IS NULL
            """, ct, ("result", output?.GetRawText()), ("now", now), ("retry", now.AddMinutes(5)), ("retryable", retryable),
            ("capture", capture), ("processor", CaptureProcessors.ResultKey(frozen.Stage)), ("run", item.RunId));
    }

    private static (Guid Capture, Guid Link) InputIds(StepItem item)
    {
        var payload = item.Payload!.Value;
        return (payload.GetProperty("captureId").GetGuid(), payload.GetProperty("linkId").GetGuid());
    }
}
