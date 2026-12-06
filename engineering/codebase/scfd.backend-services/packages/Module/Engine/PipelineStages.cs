using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Reads and updates the staged source console over the shared SCFD schema.</summary>
public sealed class PipelineStages(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IEnumerable<ISourceAdapter> adapters,
    IEnumerable<IStepBroker> brokers,
    TimeProvider clock, IServiceProvider services, IServiceProviderIsKeyedService keyedServices)
{
    private static readonly WorkKind[] Kinds = [.. PipelineStageKinds.All];

    /// <summary>Tells whether a section can run a stage: the source is readable and the pipeline active, the adapter plans
    /// the stage's steps, and discovery has a published catalog for the section. The stage list and the source summary share it.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="source">The section's source.</param>
    /// <param name="descriptor">The serving adapter's descriptor, empty without one.</param>
    /// <param name="catalog">The section's discovery catalog (<see cref="RunPlanner.DiscoverySection"/>).</param>
    /// <param name="kind">The stage.</param>
    internal static bool IsAvailable(PipelineModel pipeline, PostSourceModel source, AdapterDescriptor descriptor,
        PostSourceSectionDefinition? catalog, WorkKind kind) =>
        pipeline.State == PipelineState.Active && PostSourceCollectionSelection.CanRead(source)
        && RunPlanner.StageSteps(descriptor, kind).Count > 0 && (kind != WorkKind.PostPreviewCapture || catalog is not null);

    /// <summary>Returns the SQL of a one-row derived table that counts a section's discovered items waiting for a details
    /// capture: <c>pending</c>, the queued ones, and <c>failed</c>, the failed ones with the parked included — the Post
    /// FollowUp Capture stage's <c>Pending</c> and <c>Failed</c>; the stage list and the source summary share it.</summary>
    /// <param name="pipeline">The SQL expression naming the section's pipeline.</param>
    internal static string PostFollowUpCaptureBacklog(string pipeline) => $"""
        (SELECT count(*) FILTER (WHERE d.detail_state='pending') AS pending,
                count(*) FILTER (WHERE d.detail_state='failed') AS failed
         FROM scfd.discovery_scopes s JOIN scfd.discoveries d ON d.id=s.discovery_id
         WHERE s.pipeline_id={pipeline} AND d.detail_state IN ('pending','failed'))
        """;

    /// <summary>Returns an adapter's descriptor for a source, or an empty one when no adapter serves it.</summary>
    /// <param name="adapter">The serving adapter.</param>
    /// <param name="source">The source.</param>
    internal static AdapterDescriptor Describe(ISourceAdapter? adapter, PostSourceModel source) => adapter?.Describe(source)
        ?? new AdapterDescriptor { Steps = [], Plans = new Dictionary<WorkKind, IReadOnlyList<string>>() };

    /// <summary>Resolves one registered section by its instance configuration identity.</summary>
    public async Task<Guid?> FindSectionAsync(string? source, PostSourceFamily? family, string? sectionUrl,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(source))
            return null;

        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = EngineSql.Command(connection, null, """
            SELECT p.id FROM scfd.pipelines p JOIN scfd.post_sources s ON s.id=p.post_source_id
            WHERE s.handle=@source AND (@family::text IS NULL OR s.family::text=@family)
              AND (p.scope->>'url') IS NOT DISTINCT FROM @url::text
            LIMIT 2
            """, ("source", source), ("url", sectionUrl),
            ("family", family is { } value ? SnakeCaseEnum<PostSourceFamily>.ToText(value) : null));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        Guid id = reader.GetGuid(0);

        return await reader.ReadAsync(ct) ? null : id;
    }

    /// <summary>Reads the three stages for an already authorized source section.</summary>
    public async Task<IReadOnlyList<PipelineStageModel>> ListAsync(PipelineModel pipeline, PostSourceModel source, CancellationToken ct)
    {
        var adapter = adapters.LastOrDefault(item => item.CanServe(source));
        var descriptor = Describe(adapter, source);
        await using var connection = await database.OpenConnectionAsync(ct);
        var recent = new List<RunModel>();
        await using (var command = EngineSql.Command(connection, null, $"""
            SELECT recent.* FROM (VALUES ('post_preview_capture'),('post_follow_up_capture'),('post_content_processing')) stage(kind)
            CROSS JOIN LATERAL (
                SELECT {EngineSql.RunColumns} FROM scfd.runs WHERE pipeline_id=@pipeline AND kind=stage.kind
                ORDER BY queued_at DESC,id DESC LIMIT 5
            ) recent ORDER BY recent.queued_at DESC,recent.id DESC
            """, ("pipeline", pipeline.Id)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                recent.Add(EngineSql.Run(reader));
        }
        var pending = new Dictionary<WorkKind, long?>();
        long failed;
        await using (var command = EngineSql.Command(connection, null, $"""
            SELECT (SELECT count(*) FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND completed_at IS NULL),
                   backlog.pending,backlog.failed
            FROM {PostFollowUpCaptureBacklog("@pipeline")} backlog
            """, ("pipeline", pipeline.Id)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            await reader.ReadAsync(ct);
            pending[WorkKind.PostPreviewCapture] = reader.GetInt64(0);
            pending[WorkKind.PostFollowUpCapture] = reader.GetInt64(1);
            failed = reader.GetInt64(2);
        }
        var catalog = RunPlanner.DiscoverySection(adapter, source, pipeline.Scope);
        var processorLabels = CaptureProcessors.PublicLabels(services, source);
        string[] processorKeys = [.. processorLabels.Keys];
        var processOptions = RunPlanner.StageOptions(pipeline, WorkKind.PostContentProcessing)!;
        var readiness = await CaptureProcessors.PreflightAsync(
            CaptureProcessors.Resolve(services, processOptions), source, processOptions, ct);

        return Kinds.Select(kind =>
        {
            var steps = RunPlanner.StageSteps(descriptor, kind);
            var options = RunPlanner.StageOptions(pipeline, kind)!;
            var processor = kind == WorkKind.PostContentProcessing ? CaptureProcessors.Resolve(services, options) : null;
            if (processor is not null)
                options = options with { Processor = processor.Key };

            return new PipelineStageModel(kind, IsAvailable(pipeline, source, descriptor, catalog, kind),
                pipeline.Schedules.FirstOrDefault(schedule => schedule.Kind == kind), options,
                pending.GetValueOrDefault(kind), kind == WorkKind.PostFollowUpCapture ? failed : null,
                recent.Where(run => PipelineStageKinds.StageOf(run.Kind) == kind).ToArray())
            {
                Catalog = kind == WorkKind.PostPreviewCapture ? catalog : null,
                ProcessorKeys = kind == WorkKind.PostContentProcessing ? processorKeys : [],
                ProcessorLabels = kind == WorkKind.PostContentProcessing ? processorLabels : new Dictionary<string, string>(),
                OperationKeys = PlanOf(kind, steps, adapter?.Key, processor),
                ReadinessError = kind == WorkKind.PostContentProcessing ? readiness?.Message : null,
            };
        }).ToArray();
    }

    private IReadOnlyList<string> PlanOf(WorkKind kind, IReadOnlyList<string> steps, string? adapterKey, ICaptureProcessor? processor)
    {
        if (kind == WorkKind.PostContentProcessing)
            return CaptureProcessingService.OperationKeys(processor);

        var operations = new List<string>();
        foreach (var step in steps)
        {
            var broker = brokers.LastOrDefault(row => row.AdapterKey == adapterKey && row.StepKey == step);
            operations.AddRange(broker?.OperationKeys is { Count: > 0 } keys ? keys : [step]);
        }

        if (operations.Count == 0)
            return operations;

        if (kind == WorkKind.PostFollowUpCapture)
            operations.AddRange(["normalize-capture", "save-capture"]);
        else
            operations.Add("save-discoveries");

        return operations;
    }

    /// <summary>Saves one stage without replacing any other schedule on its section.</summary>
    public async Task<Result<bool>> SaveAsync(PipelineModel pipeline, PostSourceModel source, ScheduleDeclaration schedule,
        bool seedOnly, CancellationToken ct)
    {
        if (!Kinds.Contains(schedule.Kind) || schedule.Stage is null)
            return Invalid("Select a stage and provide its settings.");
        // A startup seed never touches a pipeline whose schedules were turned off automatically.
        if (seedOnly && pipeline.AutoOff is not null)
            return Result<bool>.Ok(false);
        if (RegistrationRules.ValidateSchedules([schedule], key => CaptureProcessors.IsRegistered(keyedServices, key)) is { } invalid)
            return Result<bool>.Fail(invalid);

        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await EngineSql.ExecuteAsync(connection, transaction,
            "SELECT pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))", ct);
        var kind = SnakeCaseEnum<WorkKind>.ToText(schedule.Kind);
        if (schedule.Kind == WorkKind.PostContentProcessing && schedule.IsEnabled && schedule.Mode != ScheduleMode.Manual)
        {
            await using var command = EngineSql.Command(connection, transaction, """
                SELECT EXISTS (SELECT 1 FROM scfd.schedules
                           WHERE pipeline_id=@pipeline AND kind=@kind AND stage_options IS NOT NULL),
                       COALESCE(@disabled::boolean, (SELECT stage_options->>'isDisabled'='true'
                           FROM scfd.schedules WHERE pipeline_id=@pipeline AND kind=@kind), false)
                """, ("pipeline", pipeline.Id), ("kind", kind), ("disabled", schedule.Stage.IsDisabled));
            bool exists;
            bool disabled;
            await using (var reader = await command.ExecuteReaderAsync(ct))
            {
                await reader.ReadAsync(ct);
                exists = reader.GetBoolean(0);
                disabled = reader.GetBoolean(1);
            }

            if (seedOnly && exists)
                return Result<bool>.Ok(false);
            if (!disabled && await CaptureProcessors.PreflightAsync(CaptureProcessors.Resolve(services, schedule.Stage),
                    source, schedule.Stage, ct, automatic: true) is { } processingError)
                return Result<bool>.Fail(processingError);
        }
        if ((schedule.Kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture) && schedule.IsEnabled && schedule.Mode != ScheduleMode.Manual)
        {
            await using var command = EngineSql.Command(connection, transaction, """
                SELECT EXISTS (SELECT 1 FROM scfd.schedules
                           WHERE pipeline_id=@pipeline AND kind=@kind AND stage_options IS NOT NULL),
                       COALESCE(@disabled::boolean, (SELECT stage_options->>'isDisabled'='true'
                           FROM scfd.schedules WHERE pipeline_id=@pipeline AND kind=@kind), false),
                       EXISTS (SELECT 1 FROM scfd.schedules
                           WHERE pipeline_id=@pipeline AND kind='capture' AND is_enabled AND mode<>'manual')
                """, ("pipeline", pipeline.Id), ("kind", kind), ("disabled", schedule.Stage.IsDisabled));
            await using var reader = await command.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);

            if (seedOnly && reader.GetBoolean(0))
                return Result<bool>.Ok(false);

            if (!reader.GetBoolean(1))
            {
                // Startup seeds fill missing options without changing the section's chosen capture path.
                if (reader.GetBoolean(2))
                    return seedOnly ? Result<bool>.Ok(false) : Invalid(RegistrationRules.SchedulePathConflict);
                if (schedule.Kind == WorkKind.PostPreviewCapture
                    && RunPlanner.DiscoverySection(adapters.LastOrDefault(adapter => adapter.CanServe(source)), source, pipeline.Scope) is null)
                    return Invalid("This pipeline has no published discovery catalog.");
            }
        }
        var now = clock.GetUtcNow();
        bool tracksLiveness = !seedOnly && schedule.Kind is WorkKind.PostPreviewCapture or WorkKind.PostFollowUpCapture;
        bool wasLive = tracksLiveness && await IsLiveAsync(connection, transaction, pipeline.Id, kind, ct);
        int changed = await EngineSql.ExecuteAsync(connection, transaction, """
            INSERT INTO scfd.schedules(id,pipeline_id,kind,mode,every_interval,max_interval,cron,
                time_zone,window_start,window_end,is_enabled,created_at,stage_options)
            VALUES(@id,@pipeline,@kind,@mode,@every,@max,@cron,@zone,@start,@end,@enabled,@now,@stage::jsonb)
            ON CONFLICT(pipeline_id,kind) DO UPDATE SET
                mode=excluded.mode,every_interval=excluded.every_interval,max_interval=excluded.max_interval,cron=excluded.cron,
                time_zone=excluded.time_zone,window_start=excluded.window_start,window_end=excluded.window_end,
                is_enabled=excluded.is_enabled,
                stage_options=CASE WHEN excluded.stage_options->>'isDisabled' IS NULL
                    AND scfd.schedules.stage_options->>'isDisabled' IS NOT NULL
                    THEN jsonb_set(excluded.stage_options,'{isDisabled}',scfd.schedules.stage_options->'isDisabled')
                    ELSE excluded.stage_options END,
                next_due_at=CASE WHEN (scfd.schedules.mode,scfd.schedules.every_interval,scfd.schedules.max_interval,
                    scfd.schedules.cron,scfd.schedules.time_zone,scfd.schedules.window_start,scfd.schedules.window_end,
                    scfd.schedules.is_enabled, scfd.schedules.stage_options->>'startsOn',
                    coalesce(scfd.schedules.stage_options->>'isDisabled','false')) IS DISTINCT FROM
                    (excluded.mode,excluded.every_interval,excluded.max_interval,excluded.cron,excluded.time_zone,
                    excluded.window_start,excluded.window_end,excluded.is_enabled,excluded.stage_options->>'startsOn',
                    coalesce(excluded.stage_options->>'isDisabled',scfd.schedules.stage_options->>'isDisabled','false'))
                    THEN NULL ELSE scfd.schedules.next_due_at END
            WHERE NOT @seed OR scfd.schedules.stage_options IS NULL
            """, ct, ("id", Guid.CreateVersion7(now)), ("pipeline", pipeline.Id),
            ("kind", kind), ("mode", SnakeCaseEnum<ScheduleMode>.ToText(schedule.Mode)),
            ("every", schedule.Every), ("max", schedule.MaxEvery), ("cron", schedule.Cron?.Trim()), ("zone", schedule.TimeZone),
            ("start", schedule.Window?.Start), ("end", schedule.Window?.End), ("enabled", schedule.IsEnabled), ("now", now),
            ("stage", StoreJson.Write(schedule.Stage)), ("seed", seedOnly));
        // A row turned back on starts the failed-run count again and clears the turn-off record; a live row saved as it was does not.
        if (tracksLiveness && !wasLive && await IsLiveAsync(connection, transaction, pipeline.Id, kind, ct))
            await PipelineAutoOff.ResumeAsync(connection, transaction, pipeline.Id, now, ct);
        await transaction.CommitAsync(ct);

        return Result<bool>.Ok(changed > 0);
    }

    /// <summary>Lists one bounded page of catalog discoveries in an authorized section.</summary>
    public async Task<IReadOnlyList<PipelineDiscoveryModel>> DiscoveriesAsync(Guid pipelineId, string? state, int offset, int limit,
        CancellationToken ct)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = EngineSql.Command(connection, null, """
            SELECT d.id,d.external_key,d.url,d.title,d.published_at,s.last_seen_at,s.catalog_url,d.detail_state,
                d.next_detail_at,l.post_id,d.native_fields
            FROM scfd.discovery_scopes s JOIN scfd.discoveries d ON d.id=s.discovery_id
            LEFT JOIN scfd.post_links l ON l.id=d.link_id
            WHERE s.pipeline_id=@pipeline AND (@state::text IS NULL OR d.detail_state=@state)
            ORDER BY s.last_seen_at DESC,s.discovery_id LIMIT @limit OFFSET @offset
            """, ("pipeline", pipelineId), ("state", state), ("limit", limit), ("offset", offset));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<PipelineDiscoveryModel>();
        while (await reader.ReadAsync(ct))
            rows.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), String(reader, 3), Date(reader, 4),
                reader.GetFieldValue<DateTimeOffset>(5), reader.GetString(6),
                SnakeCaseEnum<DiscoveryState>.Parse(reader.GetString(7)), reader.GetFieldValue<DateTimeOffset>(8),
                reader.IsDBNull(9) ? null : reader.GetGuid(9),
                reader.IsDBNull(10) ? null : JsonSerializer.Deserialize<JsonElement>(reader.GetString(10))));

        return rows;
    }

    /// <summary>Lists the claims of an authorized run, with the operations inside each attempt.</summary>
    public async Task<IReadOnlyList<RunAttemptModel>> AuditAsync(Guid runId, int offset, int limit, CancellationToken ct,
        bool isNewestFirst = false)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        string ordering = isNewestFirst ? "a.started_at DESC,a.work_item_id DESC,a.attempt DESC"
            : "a.started_at,a.work_item_id,a.attempt";
        await using var command = EngineSql.Command(connection, null, $"""
            SELECT a.work_item_id,w.step,COALESCE(w.payload->>'url',w.target),a.attempt,a.started_at,a.finished_at,
                a.outcome,a.message,a.retry_at,a.http_status,a.discovered,a.operations
            FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id
            WHERE a.run_id=@run ORDER BY {ordering} LIMIT @limit OFFSET @offset
            """, ("run", runId), ("limit", limit), ("offset", offset));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<RunAttemptModel>();
        while (await reader.ReadAsync(ct))
        {
            var finished = Date(reader, 5);
            var operations = JsonSerializer.Deserialize<RunOperationModel[]>(reader.GetString(11), JsonOptionsConstants.Default) ?? [];
            if (finished is { } end)
                for (int i = 0; i < operations.Length; i++)
                {
                    var operation = operations[i];
                    if (operation.FinishedAtUtc is null)
                        operations[i] = operation with
                        {
                            FinishedAtUtc = end,
                            Result = new(StepOperationStatus.Interrupted, Message: "The attempt ended during this operation."),
                        };
                }
            rows.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3),
                reader.GetFieldValue<DateTimeOffset>(4), finished, String(reader, 6) is { } outcome ? SnakeCaseEnum<RunAttemptOutcome>.Parse(outcome) : null, String(reader, 7), Date(reader, 8),
                reader.IsDBNull(9) ? null : reader.GetInt16(9), reader.GetInt32(10)) { Operations = operations });
        }

        return rows;
    }

    /// <summary>Reads whether the stored row is one the scheduler would run: enabled, not manual and not stage-disabled.</summary>
    private static async Task<bool> IsLiveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid pipelineId, string kind,
        CancellationToken ct)
    {
        await using var command = EngineSql.Command(connection, transaction, """
            SELECT EXISTS (SELECT 1 FROM scfd.schedules WHERE pipeline_id=@pipeline AND kind=@kind AND is_enabled AND mode<>'manual'
                AND stage_options->>'isDisabled' IS DISTINCT FROM 'true')
            """, ("pipeline", pipelineId), ("kind", kind));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    private static Result<bool> Invalid(string message) => Result<bool>.Fail(AppErrorFactory.Validation(message));
    private static DateTimeOffset? Date(NpgsqlDataReader reader, int index) => reader.IsDBNull(index)
        ? null : reader.GetFieldValue<DateTimeOffset>(index);
    private static string? String(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
}
