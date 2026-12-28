using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Enums;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoD.Sdk.Beta.Be.Web.Contracts.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Reads and updates the staged source console over the shared SCFD schema.</summary>
public sealed class PipelineStages(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    SourceReaders readers,
    IEnumerable<IStepBroker> brokers,
    IUtcClock clock, IServiceProvider services, IServiceProviderIsKeyedService keyedServices)
{
    private static readonly WorkType[] Types = [.. PipelineStageKinds.All];

    /// <summary>Tells whether a section's settings allow a stage, apart from whether this host loaded the source.</summary>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="source">The section's source.</param>
    /// <param name="descriptor">The serving adapter's descriptor, empty without one.</param>
    /// <param name="catalog">The section's discovery catalog (<see cref="RunPlanner.DiscoverySection"/>).</param>
    /// <param name="kind">The stage.</param>
    internal static bool IsAvailable(PipelineModel pipeline, ContentSourceModel source, AdapterDescriptor descriptor,
        ContentSourceSectionDefinition? catalog, WorkType kind) =>
        pipeline.Status == PipelineStatus.Active && ContentSourceCollectionSelection.CanRead(source)
        && RunPlanner.StageSteps(descriptor, kind).Count > 0 && (kind != WorkType.PostPreviewCapture || catalog is not null);

    /// <summary>Returns the SQL counting a section's items waiting for a details capture: pending and failed.</summary>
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
    internal static AdapterDescriptor Describe(ISourceAdapter? adapter, ContentSourceModel source) => adapter?.Describe(source)
        ?? new AdapterDescriptor { Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>() };

    /// <summary>Resolves one registered section by its source key and section url.</summary>
    public async Task<Guid?> FindSectionAsync(string? source, string? sectionUrl, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(source))
            return null;

        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT p.id FROM scfd.pipelines p JOIN scfd.content_sources s ON s.id=p.content_source_id
            WHERE s.key=@source AND (p.scope->>'url') IS NOT DISTINCT FROM @url::text
            LIMIT 2
            """, ("source", source), ("url", sectionUrl));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        Guid id = reader.GetGuid(0);

        return await reader.ReadAsync(ct) ? null : id;
    }

    /// <summary>Reads the three stages for an already authorized source section.</summary>
    /// <remarks>A source this host did not load has no available stage and no next due time.</remarks>
    public async Task<IReadOnlyList<PipelineStageModel>> ListAsync(PipelineModel pipeline, ContentSourceModel source, CancellationToken ct)
    {
        var adapter = readers.Of(source);
        var descriptor = Describe(adapter, source);
        await using var connection = await database.OpenConnectionAsync(ct);
        var recent = new List<RunModel>();
        await using (var command = connection.Command(null, $"""
            SELECT recent.* FROM (VALUES ('post_preview_capture'),('post_follow_up_capture'),('post_content_processing')) stage(type)
            CROSS JOIN LATERAL (
                SELECT {RunSqlConstants.Columns} FROM scfd.runs WHERE pipeline_id=@pipeline AND type=stage.type
                ORDER BY queued_at DESC,id DESC LIMIT 5
            ) recent ORDER BY recent.queued_at DESC,recent.id DESC
            """, ("pipeline", pipeline.Id)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                recent.Add(RunMapper.ToModel(reader));
        }
        var pending = new Dictionary<WorkType, long?>();
        long failed;
        await using (var command = connection.Command(null, $"""
            SELECT (SELECT count(*) FROM scfd.catalog_pages WHERE pipeline_id=@pipeline AND completed_at IS NULL),
                   backlog.pending,backlog.failed
            FROM {PostFollowUpCaptureBacklog("@pipeline")} backlog
            """, ("pipeline", pipeline.Id)))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            await reader.ReadAsync(ct);
            pending[WorkType.PostPreviewCapture] = reader.GetInt64(0);
            pending[WorkType.PostFollowUpCapture] = reader.GetInt64(1);
            failed = reader.GetInt64(2);
        }
        var catalog = RunPlanner.DiscoverySection(adapter, source, pipeline.Scope);
        var processorLabels = CaptureProcessors.PublicLabels(services, source);
        string[] processorKeys = [.. processorLabels.Keys];
        var processOptions = RunPlanner.StageOptions(pipeline, WorkType.PostContentProcessing)!;
        var readiness = await CaptureProcessors.PreflightAsync(
            CaptureProcessors.Resolve(services, processOptions), source, processOptions, ct);
        bool isLoaded = services.GetRequiredService<EligibleContentSources>().Contains(source.Id);

        return Types.Select(kind =>
        {
            var steps = RunPlanner.StageSteps(descriptor, kind);
            var options = RunPlanner.StageOptions(pipeline, kind)!;
            var processor = kind == WorkType.PostContentProcessing ? CaptureProcessors.Resolve(services, options) : null;
            if (processor is not null)
                options = options with { Processor = processor.Key };
            var schedule = pipeline.Schedules.FirstOrDefault(row => row.Type == kind);
            if (!isLoaded && schedule is not null)
                schedule = schedule with { NextDueAtUtc = null };

            return new PipelineStageModel(kind, isLoaded && IsAvailable(pipeline, source, descriptor, catalog, kind), schedule, options,
                pending.GetValueOrDefault(kind), kind == WorkType.PostFollowUpCapture ? failed : null,
                recent.Where(run => PipelineStageKinds.StageOf(run.Type) == kind).ToArray())
            {
                Catalog = kind == WorkType.PostPreviewCapture ? catalog : null,
                ProcessorKeys = kind == WorkType.PostContentProcessing ? processorKeys : [],
                ProcessorLabels = kind == WorkType.PostContentProcessing ? processorLabels : new Dictionary<string, string>(),
                OperationKeys = PlanOf(kind, steps, adapter?.Key, processor),
                ReadinessError = kind == WorkType.PostContentProcessing ? readiness?.Message : null,
            };
        }).ToArray();
    }

    private IReadOnlyList<string> PlanOf(WorkType kind, IReadOnlyList<string> steps, string? adapterKey, ICaptureProcessor? processor)
    {
        if (kind == WorkType.PostContentProcessing)
            return CaptureProcessingService.OperationKeys(processor);

        var operations = new List<string>();
        foreach (var step in steps)
        {
            var broker = brokers.SingleOrDefault(row => row.AdapterKey == adapterKey && row.StepKey == step);
            operations.AddRange(broker?.OperationKeys is { Count: > 0 } keys ? keys : [step]);
        }

        if (operations.Count == 0)
            return operations;

        if (kind == WorkType.PostFollowUpCapture)
            operations.AddRange(["normalize-capture", "save-capture"]);
        else
            operations.Add("save-discoveries");

        return operations;
    }

    /// <summary>Saves one stage without replacing any other schedule on its section.</summary>
    /// <remarks>A saved "off" is marked as the operator's; a startup seed leaves a marked row as it is.</remarks>
    public async Task<Result<bool>> SaveAsync(PipelineModel pipeline, ContentSourceModel source, ScheduleDeclaration schedule,
        bool seedOnly, CancellationToken ct)
    {
        if (!Types.Contains(schedule.Type) || schedule.Stage is null)
            return Invalid("Select a stage and provide its settings.");
        // A startup seed never touches a pipeline whose schedules were turned off automatically.
        if (seedOnly && pipeline.AutoOff is not null)
            return Result<bool>.Ok(false);
        if (RegistrationRules.ValidateSchedules([schedule], clock.UtcNow, key => CaptureProcessors.IsRegistered(keyedServices, key)) is { } invalid)
            return Result<bool>.Fail(invalid);

        await using var connection = await database.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.ExecuteAsync(transaction,
            AdvisoryLocks.LockScheduler, ct);
        var kind = SnakeCaseEnum<WorkType>.ToText(schedule.Type);
        if (schedule.Type == WorkType.PostContentProcessing && schedule.IsEnabled && schedule.ModeType != ScheduleModeType.Manual)
        {
            await using var command = connection.Command(transaction, """
                SELECT EXISTS (SELECT 1 FROM scfd.schedules
                           WHERE pipeline_id=@pipeline AND type=@kind AND (stage_options IS NOT NULL OR turned_off_at IS NOT NULL)),
                       COALESCE(@disabled::boolean, (SELECT stage_options->>'isDisabled'='true'
                           FROM scfd.schedules WHERE pipeline_id=@pipeline AND type=@kind), false)
                """, ("pipeline", pipeline.Id), ("kind", kind), ("disabled", schedule.Stage.IsDisabled));
            bool isKept;
            bool disabled;
            await using (var reader = await command.ExecuteReaderAsync(ct))
            {
                await reader.ReadAsync(ct);
                isKept = reader.GetBoolean(0);
                disabled = reader.GetBoolean(1);
            }

            if (seedOnly && isKept)
                return Result<bool>.Ok(false);
            if (!disabled && await CaptureProcessors.PreflightAsync(CaptureProcessors.Resolve(services, schedule.Stage),
                    source, schedule.Stage, ct, automatic: true) is { } processingError)
                return Result<bool>.Fail(processingError);
        }
        if ((schedule.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture) && schedule.IsEnabled && schedule.ModeType != ScheduleModeType.Manual)
        {
            await using var command = connection.Command(transaction, """
                SELECT EXISTS (SELECT 1 FROM scfd.schedules
                           WHERE pipeline_id=@pipeline AND type=@kind AND (stage_options IS NOT NULL OR turned_off_at IS NOT NULL)),
                       COALESCE(@disabled::boolean, (SELECT stage_options->>'isDisabled'='true'
                           FROM scfd.schedules WHERE pipeline_id=@pipeline AND type=@kind), false),
                       EXISTS (SELECT 1 FROM scfd.schedules
                           WHERE pipeline_id=@pipeline AND type='capture' AND is_enabled AND mode_type<>'manual')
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
                if (schedule.Type == WorkType.PostPreviewCapture
                    && RunPlanner.DiscoverySection(readers.Of(source), source, pipeline.Scope) is null)
                    return Invalid("This pipeline has no published discovery catalog.");
            }
        }
        var now = clock.UtcNow;
        bool tracksLiveness = !seedOnly && schedule.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture;
        bool wasLive = tracksLiveness && await IsLiveAsync(connection, transaction, pipeline.Id, kind, ct);
        int changed = await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.schedules(id,pipeline_id,type,mode_type,every_interval,max_interval,cron,
                time_zone,window_start,window_end,is_enabled,turned_off_at,created_at,stage_options)
            VALUES(@id,@pipeline,@kind,@mode,@every,@max,@cron,@zone,@start,@end,@enabled,@off,@now,@stage::jsonb)
            ON CONFLICT(pipeline_id,type) DO UPDATE SET
                mode_type=excluded.mode_type,every_interval=excluded.every_interval,max_interval=excluded.max_interval,cron=excluded.cron,
                time_zone=excluded.time_zone,window_start=excluded.window_start,window_end=excluded.window_end,
                is_enabled=excluded.is_enabled,
                turned_off_at=CASE WHEN excluded.turned_off_at IS NOT NULL
                    THEN coalesce(scfd.schedules.turned_off_at,excluded.turned_off_at) END,
                stage_options=CASE WHEN excluded.stage_options->>'isDisabled' IS NULL
                    AND scfd.schedules.stage_options->>'isDisabled' IS NOT NULL
                    THEN jsonb_set(excluded.stage_options,'{isDisabled}',scfd.schedules.stage_options->'isDisabled')
                    ELSE excluded.stage_options END,
                next_due_at=CASE WHEN (scfd.schedules.mode_type,scfd.schedules.every_interval,scfd.schedules.max_interval,
                    scfd.schedules.cron,scfd.schedules.time_zone,scfd.schedules.window_start,scfd.schedules.window_end,
                    scfd.schedules.is_enabled, scfd.schedules.stage_options->>'startsOn',
                    coalesce(scfd.schedules.stage_options->>'isDisabled','false')) IS DISTINCT FROM
                    (excluded.mode_type,excluded.every_interval,excluded.max_interval,excluded.cron,excluded.time_zone,
                    excluded.window_start,excluded.window_end,excluded.is_enabled,excluded.stage_options->>'startsOn',
                    coalesce(excluded.stage_options->>'isDisabled',scfd.schedules.stage_options->>'isDisabled','false'))
                    THEN NULL ELSE scfd.schedules.next_due_at END
            WHERE NOT @seed OR (scfd.schedules.stage_options IS NULL AND scfd.schedules.turned_off_at IS NULL)
            """, ct, ("id", Guid.CreateVersion7(now)), ("pipeline", pipeline.Id),
            ("kind", kind), ("mode", SnakeCaseEnum<ScheduleModeType>.ToText(schedule.ModeType)),
            ("every", schedule.Every), ("max", schedule.MaxEvery), ("cron", schedule.Cron?.Trim()), ("zone", schedule.TimeZone),
            ("start", schedule.Window?.Start), ("end", schedule.Window?.End), ("enabled", schedule.IsEnabled), ("now", now),
            ("off", schedule.IsEnabled || seedOnly ? null : now),
            ("stage", StoreJson.Write(schedule.Stage)), ("seed", seedOnly));
        // A row turned back on restarts the failed-run count and clears the turn-off record.
        if (tracksLiveness && !wasLive && await IsLiveAsync(connection, transaction, pipeline.Id, kind, ct))
            await PipelineAutoOff.ResumeAsync(connection, transaction, pipeline.Id, now, ct);
        await transaction.CommitAsync(ct);

        return Result<bool>.Ok(changed > 0);
    }

    /// <summary>Lists one page of catalog discoveries in an authorized section, the newest found first.</summary>
    /// <remarks>A page starts after the section's first sighting of a discovery, which no later run changes.</remarks>
    /// <param name="pipelineId">The section's pipeline.</param>
    /// <param name="state">The detail status to keep, or null for every one.</param>
    /// <param name="cursor">The previous page's <c>next</c>, or null for the first page.</param>
    /// <param name="limit">The page size.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The page, or a validation failure for a malformed cursor or one of another section's list.</returns>
    public async Task<Result<CursorPage<PipelineDiscoveryModel>>> DiscoveriesAsync(Guid pipelineId, string? state, string? cursor,
        int limit, CancellationToken ct)
    {
        DateTimeOffset? seenBefore = null;
        Guid? afterId = null;
        if (!string.IsNullOrEmpty(cursor))
        {
            if (!PageTokenMapper.TryDecode(cursor, [typeof(Guid), typeof(DateTimeOffset), typeof(Guid)], out var keys)
                || keys[0] is not Guid owner || owner != pipelineId || keys[1] is not DateTimeOffset firstSeen || keys[2] is not Guid id)
                return Result<CursorPage<PipelineDiscoveryModel>>.Fail(AppErrorFactory.Validation(
                    "The cursor is malformed or belongs to another section's list: pass the previous page's next value."));

            (seenBefore, afterId) = (firstSeen.ToUniversalTime(), id);
        }

        await using var connection = await database.OpenConnectionAsync(ct);
        await using var command = connection.Command(null, """
            SELECT d.id,d.external_key,d.url,d.title,d.published_at,s.last_seen_at,s.catalog_url,d.detail_state,
                d.next_detail_at,l.post_id,d.native_fields,s.first_seen_at
            FROM scfd.discovery_scopes s JOIN scfd.discoveries d ON d.id=s.discovery_id
            LEFT JOIN scfd.post_links l ON l.id=d.link_id
            WHERE s.pipeline_id=@pipeline AND (@state::text IS NULL OR d.detail_state=@state)
                AND (@seen::timestamptz IS NULL OR (s.first_seen_at,s.discovery_id)<(@seen::timestamptz,@after::uuid))
            ORDER BY s.first_seen_at DESC,s.discovery_id DESC LIMIT @limit
            """, ("pipeline", pipelineId), ("state", state), ("seen", seenBefore), ("after", afterId), ("limit", limit + 1));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<PipelineDiscoveryModel>();
        string next = cursor ?? "";
        bool hasMore = false;
        while (await reader.ReadAsync(ct))
        {
            // One row past the page only tells that another page waits.
            if (rows.Count == limit)
            {
                hasMore = true;
                break;
            }

            rows.Add(new(reader.GetGuid(0), reader.GetString(1), reader.GetString(2), String(reader, 3), Date(reader, 4),
                reader.GetFieldValue<DateTimeOffset>(5), reader.GetString(6),
                SnakeCaseEnum<DiscoveryStatus>.Parse(reader.GetString(7)), reader.GetFieldValue<DateTimeOffset>(8),
                reader.IsDBNull(9) ? null : reader.GetGuid(9),
                reader.IsDBNull(10) ? null : JsonSerializer.Deserialize<JsonElement>(reader.GetString(10))));
            next = PageTokenMapper.Encode([pipelineId, reader.GetFieldValue<DateTimeOffset>(11), rows[^1].Id]);
        }

        return Result<CursorPage<PipelineDiscoveryModel>>.Ok(
            new CursorPage<PipelineDiscoveryModel> { Data = rows, Next = next, HasMore = hasMore });
    }

    /// <summary>Lists the claims of an authorized run, with the operations inside each attempt.</summary>
    public async Task<IReadOnlyList<RunAttemptModel>> AuditAsync(Guid runId, int offset, int limit, CancellationToken ct,
        bool isNewestFirst = false)
    {
        await using var connection = await database.OpenConnectionAsync(ct);
        string ordering = isNewestFirst ? "a.started_at DESC,a.work_item_id DESC,a.attempt DESC"
            : "a.started_at,a.work_item_id,a.attempt";
        await using var command = connection.Command(null, $"""
            SELECT a.work_item_id,w.step,COALESCE(w.payload->>'url',w.target),a.attempt,a.started_at,a.finished_at,
                a.outcome,a.message,a.retry_at,a.http_status,a.discovered,a.operations,w.section_url,c.id,a.observed_category_path
            FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id
            JOIN scfd.runs r ON r.id=a.run_id JOIN scfd.pipelines p ON p.id=r.pipeline_id
            {PostgresRunRepository.SectionCategoryJoin}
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
                reader.GetFieldValue<DateTimeOffset>(4), finished, String(reader, 6) is { } outcome ? SnakeCaseEnum<RunAttemptOutcomeType>.Parse(outcome) : null, String(reader, 7), Date(reader, 8),
                reader.IsDBNull(9) ? null : reader.GetInt16(9), reader.GetInt32(10))
            {
                Operations = operations, SectionUrl = String(reader, 12), CategoryId = reader.IsDBNull(13) ? null : reader.GetGuid(13),
                ObservedCategoryPath = String(reader, 14),
            });
        }

        return rows;
    }

    /// <summary>Reads whether the scheduler would run the row: enabled, not manual, not stage-disabled.</summary>
    private static async Task<bool> IsLiveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid pipelineId, string kind,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT EXISTS (SELECT 1 FROM scfd.schedules WHERE pipeline_id=@pipeline AND type=@kind AND is_enabled AND mode_type<>'manual'
                AND stage_options->>'isDisabled' IS DISTINCT FROM 'true')
            """, ("pipeline", pipelineId), ("kind", kind));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    private static Result<bool> Invalid(string message) => Result<bool>.Fail(AppErrorFactory.Validation(message));
    private static DateTimeOffset? Date(NpgsqlDataReader reader, int index) => reader.IsDBNull(index)
        ? null : reader.GetFieldValue<DateTimeOffset>(index);
    private static string? String(NpgsqlDataReader reader, int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
}
