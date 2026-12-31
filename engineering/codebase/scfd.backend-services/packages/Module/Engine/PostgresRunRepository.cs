using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WorkClaim = WoD.Sdk.Beta.Be.Scfd.Module.Engine.ScfdEngine.WorkClaim;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL over <c>scfd.runs</c>, <c>scfd.resource_usage</c> and the ending of a run.</summary>
internal static class PostgresRunRepository
{
    /// <summary>Holds one keyset page of a source's runs: <c>@take</c> rows plus one that marks a next page.</summary>
    internal static readonly string ContentSourceRunPageSql = ContentSourceRunPage(ranged: false);

    /// <summary>Holds the same page of the runs that finished in <c>[@from, @to)</c>; either end may be null.</summary>
    internal static readonly string ContentSourceRunRangePageSql = ContentSourceRunPage(ranged: true);

    /// <summary>Holds each pipeline's newest <c>@limit</c> runs; an empty <c>@pipelines</c> names every pipeline.</summary>
    /// <remarks>Each row ends with its pipeline's id; a pipeline without runs answers one row whose run is null.</remarks>
    internal static readonly string PipelineRunsSql = $"""
        SELECT r.*, p.id
        FROM scfd.pipelines p
        LEFT JOIN LATERAL (
            SELECT {RunSqlConstants.Columns}
            FROM scfd.runs
            WHERE pipeline_id = p.id
            ORDER BY queued_at DESC, id DESC
            LIMIT @limit) r ON true
        WHERE cardinality(@pipelines) = 0 OR p.id = ANY(@pipelines)
        ORDER BY r.queued_at DESC, r.id DESC
        """;

    /// <summary>Holds the <c>finished_at</c> range of the query's From and To; an active run drops out.</summary>
    private const string RunRangeSql =
        "finished_at >= coalesce(@from::timestamptz, '-infinity'::timestamptz) AND finished_at < coalesce(@to::timestamptz, 'infinity'::timestamptz)";

    /// <summary>Counts a ranged page's total: runs finished in <c>[@from, @to)</c> under its filters.</summary>
    internal static readonly string ContentSourceRunRangeCountSql = $"""
        SELECT coalesce(sum(c.n), 0)::int
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT count(*) AS n
            FROM scfd.runs
            WHERE pipeline_id = p.id AND {RunRangeSql}
              AND (@attention::boolean IS NULL OR {RunSqlConstants.NeedsAttention} = @attention::boolean)) c
        WHERE p.content_source_id = @source AND (@pipeline::uuid IS NULL OR p.id = @pipeline::uuid)
        """;

    private static string ContentSourceRunPage(bool ranged) => $"""
        SELECT r.*
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT {RunSqlConstants.Columns}
            FROM scfd.runs
            WHERE pipeline_id = p.id{(ranged ? " AND " + RunRangeSql : "")}
              AND (@attention::boolean IS NULL OR {RunSqlConstants.NeedsAttention} = @attention::boolean)
              AND (@queued::timestamptz IS NULL OR (queued_at, id) < (@queued::timestamptz, @after::uuid))
            ORDER BY queued_at DESC, id DESC
            LIMIT @take) r
        WHERE p.content_source_id = @source AND (@pipeline::uuid IS NULL OR p.id = @pipeline::uuid)
        ORDER BY r.queued_at DESC, r.id DESC
        LIMIT @take
        """;

    /// <summary>Holds the source's runs counted per pipeline over the whole history; none counts zero.</summary>
    internal static readonly string ContentSourceRunCountsSql = $"""
        SELECT p.id, c.total, c.attention
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT count(*)::int AS total, (count(*) FILTER (WHERE {RunSqlConstants.NeedsAttention}))::int AS attention
            FROM scfd.runs WHERE pipeline_id = p.id) c
        WHERE p.content_source_id = @source
        ORDER BY p.id
        """;

    /// <summary>Reads one run, or null when none has the id.</summary>
    internal static async Task<RunModel?> ReadAsync(
        NpgsqlConnection connection,
        Guid runId,
        CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null,
            $"SELECT {RunSqlConstants.Columns} FROM scfd.runs WHERE id=@id", ("id", runId));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? RunMapper.ToModel(reader) : null;
    }

    /// <summary>Reads each pipeline's newest runs, newest first over all, and the ids of the pipelines read.</summary>
    internal static async Task<(List<RunModel> Runs, HashSet<Guid> PipelineIds)> GetAllAsync(
        NpgsqlConnection connection,
        Guid[] pipelineIds,
        int limit,
        CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null, PipelineRunsSql, ("pipelines", pipelineIds), ("limit", limit));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        var runs = new List<RunModel>();
        var read = new HashSet<Guid>();
        while (await reader.ReadAsync(ct))
        {
            read.Add(reader.GetGuid(reader.FieldCount - 1));
            if (!await reader.IsDBNullAsync(0, ct))
                runs.Add(RunMapper.ToModel(reader));
        }

        return (runs, read);
    }

    /// <summary>Reads the source's runs counted per pipeline over the whole history.</summary>
    internal static async Task<List<ContentSourceRunPipelineCount>> ReadContentSourceCountsAsync(
        NpgsqlConnection connection,
        Guid contentSourceId,
        CancellationToken ct)
    {
        return await connection.ReadAllAsync(null, ContentSourceRunCountsSql, reader => new ContentSourceRunPipelineCount(reader.GetGuid(0), reader.GetInt32(1), reader.GetInt32(2)), ct, ("source", contentSourceId));
    }

    /// <summary>Reads one keyset page of a source's runs, optionally those finished in <c>[from, to)</c>.</summary>
    internal static async Task<List<RunModel>> ReadContentSourcePageAsync(
        NpgsqlConnection connection,
        Guid contentSourceId,
        ContentSourceRunQuery query,
        bool ranged,
        (DateTimeOffset QueuedAt, Guid Id)? after,
        int take,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken ct)
    {
        var runs = new List<RunModel>(take);
        await using NpgsqlCommand command = connection.Command(null, ranged ? ContentSourceRunRangePageSql : ContentSourceRunPageSql,
            ("source", contentSourceId), ("pipeline", query.PipelineId), ("attention", query.IsAttentionNeeded),
            ("queued", after?.QueuedAt), ("after", after?.Id), ("take", take), ("from", from), ("to", to));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            runs.Add(RunMapper.ToModel(reader));

        return runs;
    }

    /// <summary>Counts a source's runs finished in <c>[from, to)</c> under the query's filters.</summary>
    internal static async Task<int> CountContentSourceRangeAsync(
        NpgsqlConnection connection,
        Guid contentSourceId,
        ContentSourceRunQuery query,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null, ContentSourceRunRangeCountSql, ("source", contentSourceId),
            ("pipeline", query.PipelineId), ("attention", query.IsAttentionNeeded), ("from", from), ("to", to));

        return (int)(await command.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Reads the listings a run's items were queued for and what became of each; null when none is recorded.</summary>
    /// <remarks>The run's category describes its own listing alone; another listing keeps its address.</remarks>
    internal static async Task<IReadOnlyList<RunSectionModel>?> ReadSectionsAsync(
        NpgsqlConnection connection,
        Guid runId,
        CancellationToken ct)
    {
        List<RunSectionModel> sections = await connection.ReadAllAsync(null, $"""
            SELECT w.section_url,c.id,r.status IN ('queued','running','paused'),r.type,r.completion_reason_type,
                count(*) FILTER (WHERE w.state IN ('queued','running')),count(*) FILTER (WHERE w.state IN ('done','gone')),
                count(*) FILTER (WHERE w.state NOT IN ('done','gone')),bool_or(w.attempts>0),
                array_agg(w.outcome ORDER BY w.finished_at DESC,w.id) FILTER (WHERE w.state NOT IN ('done','gone') AND w.outcome IS NOT NULL),
                coalesce(bool_or(w.target=w.section_url AND w.outcome='gone'),false)
            FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id JOIN scfd.pipelines p ON p.id=r.pipeline_id
            {SectionCategoryJoin}
            WHERE w.run_id=@run AND w.section_url IS NOT NULL
            GROUP BY w.section_url,c.id,r.id
            ORDER BY w.section_url
            """, ToSection, ct, ("run", runId));

        return sections.Count == 0 ? null : sections;
    }

    /// <summary>Joins the category row of work item <c>w</c>'s listing, when it is the one run <c>r</c> selected.</summary>
    internal const string SectionCategoryJoin = """
        LEFT JOIN scfd.content_source_categories c ON c.content_source_id=p.content_source_id
            AND c.external_key=r.frozen->'selection'->>'externalCategoryKey' AND w.section_url=r.frozen->>'sectionUrl'
        """;

    private static RunSectionModel ToSection(NpgsqlDataReader reader)
    {
        bool isActive = reader.GetBoolean(2);
        long open = reader.GetInt64(5), read = reader.GetInt64(6), unread = reader.GetInt64(7);
        RunReasonType? reason = reader.IsDBNull(4) ? null : SnakeCaseEnum<RunReasonType>.Parse(reader.GetString(4));
        FetchOutcomeType[] outcomes = reader.IsDBNull(9) ? []
            : [.. reader.GetFieldValue<string[]>(9).Select(SnakeCaseEnum<FetchOutcomeType>.Parse)];
        // The listing's own address answered 404 or 410; an ad of it, or a later page, may be gone while the listing is read.
        bool isGone = reader.GetBoolean(10);
        FetchOutcomeType? refusal = outcomes.Where(WorkCompletion.IsRefusal).Select(outcome => (FetchOutcomeType?)outcome).FirstOrDefault();
        // A walk queues its pages as it goes, so a limit can cut it with every queued item read. A follow-up queues all at once.
        bool isWalkCut = reader.GetString(3) != SnakeCaseEnum<WorkType>.ToText(WorkType.PostFollowUpCapture)
            && reason is not (null or RunReasonType.Exhausted or RunReasonType.NoItems or RunReasonType.DetailFailures);

        RunSectionStatus status = isActive && open > 0 ? RunSectionStatus.Pending
            : !reader.GetBoolean(8) ? RunSectionStatus.NotReached
            : read == 0 && refusal is not null ? RunSectionStatus.Refused
            : isGone || unread > 0 || isWalkCut ? RunSectionStatus.Stopped
            : RunSectionStatus.Read;
        bool isShort = status is RunSectionStatus.Stopped or RunSectionStatus.Refused or RunSectionStatus.NotReached;

        return new RunSectionModel
        {
            Url = reader.GetString(0), CategoryId = reader.IsDBNull(1) ? null : reader.GetGuid(1), Status = status,
            StopReasonType = isShort ? reason : null,
            FetchOutcomeType = isShort ? isGone ? FetchOutcomeType.Gone : refusal ?? outcomes.Select(outcome => (FetchOutcomeType?)outcome).FirstOrDefault() : null,
        };
    }

    /// <summary>Takes the scheduler's advisory lock until the transaction ends.</summary>
    internal static async Task LockSchedulerAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, ct);

    /// <summary>Reads whether the run belongs to a pipeline of the source.</summary>
    internal static async Task<bool> IsRunOfContentSourceAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        Guid contentSourceId,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id WHERE r.id=@run AND p.content_source_id=@source", ct,
            ("run", runId), ("source", contentSourceId)) is not null;

    /// <summary>Finishes a run that has no work left; returns its auto-off verdict, or null while work is left.</summary>
    /// <remarks>The one place that tells failed from partial, whether the work ran out or something ended the run.</remarks>
    internal static async Task<string?> FinishAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            $"""
            UPDATE scfd.runs r SET status=CASE WHEN failed>0 AND NOT ({RunSqlConstants.HasResult}) THEN 'failed'
                WHEN failed>0 OR completion_reason_type IS NOT NULL THEN 'partial' ELSE 'completed' END,
              completion_reason_type=coalesce(completion_reason_type,CASE WHEN failed=0 THEN @exhausted ELSE @detailFailures END),
              started_at=coalesce(started_at,@now),finished_at=@now
            WHERE r.id=@run AND NOT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))
            RETURNING {RunSqlConstants.Verdict}
            """, ct, ("run", runId), ("now", now), ("exhausted", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.Exhausted)),
            ("detailFailures", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.DetailFailures))) as string;

    /// <summary>Cancels an unfinished run, blocks its queued and running work and closes its open attempts.</summary>
    internal static async Task CancelAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.runs SET status='cancelled',is_cancellation_requested=true,finished_at=@now,completion_reason_type='cancelled'
            WHERE id=@id AND status IN ('queued','running','paused');
            UPDATE scfd.work_item SET state='blocked',lease_owner=NULL,lease_until=NULL,finished_at=@now,last_error=@message
            WHERE run_id=@id AND state IN ('queued','running');
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='cancelled',message=@message,message_key=@key,message_args=NULL
            WHERE run_id=@id AND finished_at IS NULL
            """, ct, ("id", runId), ("now", now), ("message", RunStepTexts.RunCancelled.Text), ("key", RunStepTexts.RunCancelled.Key));

    /// <summary>Reads the id of the pipeline's unfinished run of a kind, or null.</summary>
    internal static async Task<Guid?> FindActiveAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        WorkType kind,
        CancellationToken ct)
    {
        await using NpgsqlCommand active = connection.Command(transaction,
            "SELECT id FROM scfd.runs WHERE pipeline_id = @pipeline AND type = @kind AND status IN ('queued','running','paused')",
            ("pipeline", pipelineId), ("kind", SnakeCaseEnum<WorkType>.ToText(kind)));

        return await active.ExecuteScalarAsync(ct) is Guid existing ? existing : null;
    }

    /// <summary>Creates a run for a slot unless the slot has one; returns the rows added.</summary>
    /// <remarks>With a refusal the run is stored as failed, its message the refusal.</remarks>
    internal static async Task<int> CreateIfSlotFreeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        FrozenRun frozen,
        Guid? scheduleId,
        DateTimeOffset slot,
        IReadOnlyList<string> steps,
        LocalizableText? refusal,
        DateTimeOffset now,
        CancellationToken ct)
    {
        bool available = refusal is null;
        var sentence = StoredSentence.Columns(refusal);

        return await connection.ExecuteAsync(transaction,
            """
            INSERT INTO scfd.runs(id,pipeline_id,schedule_id,type,trigger_type,scheduled_for,frozen,status,steps,
                queued_at,finished_at,fetch_outcome_type,completion_reason_type,message,message_key,message_args,new_posts)
            VALUES(@id,@pipeline,@schedule,@kind,@trigger,@slot,@frozen::jsonb,@status,@steps::jsonb,@now,
                @finished,@outcome,@reason,@message,@key,@args::jsonb,0)
            ON CONFLICT (pipeline_id,type,scheduled_for) DO NOTHING
            """, ct,
            ("id", runId), ("pipeline", frozen.Pipeline.Id), ("schedule", scheduleId),
            ("kind", SnakeCaseEnum<WorkType>.ToText(frozen.Type)), ("trigger", SnakeCaseEnum<RunTriggerType>.ToText(scheduleId is null ? RunTriggerType.Manual : RunTriggerType.Schedule)),
            ("slot", slot), ("frozen", StoreJson.Write(frozen)), ("status", available ? "queued" : "failed"),
            ("steps", StoreJson.Write(steps)), ("now", now), ("finished", available ? null : now),
            ("outcome", available ? null : "capability_unavailable"), ("reason", available ? null : "source_outcome"),
            ("message", refusal?.Text), ("key", sentence.Key), ("args", sentence.Arguments));
    }

    /// <summary>Reads the id of the pipeline's run of a kind that holds a slot.</summary>
    internal static async Task<Guid> GetIdBySlotAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        WorkType kind,
        DateTimeOffset slot,
        CancellationToken ct)
    {
        await using NpgsqlCommand taken = connection.Command(transaction,
            "SELECT id FROM scfd.runs WHERE pipeline_id=@pipeline AND type=@kind AND scheduled_for=@slot",
            ("pipeline", pipelineId), ("kind", SnakeCaseEnum<WorkType>.ToText(kind)), ("slot", slot));

        return (Guid)(await taken.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Completes a run that has no work item at all, with the reason that it had no items.</summary>
    internal static async Task CompleteIfWithoutItemsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.runs SET status='completed',completion_reason_type=@reason,finished_at=@now
            WHERE id=@id AND NOT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@id)
            """, ct, ("id", runId), ("now", now), ("reason", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.NoItems)));

    /// <summary>Reads the pipeline's newest five runs of each stage, newest first over all.</summary>
    internal static async Task<List<RunModel>> ReadRecentStageRunsAsync(
        NpgsqlConnection connection,
        Guid pipelineId,
        CancellationToken ct)
    {
        var recent = new List<RunModel>();
        await using var command = connection.Command(null, $"""
            SELECT recent.* FROM (VALUES ('post_preview_capture'),('post_follow_up_capture'),('post_content_processing')) stage(type)
            CROSS JOIN LATERAL (
                SELECT {RunSqlConstants.Columns} FROM scfd.runs WHERE pipeline_id=@pipeline AND type=stage.type
                ORDER BY queued_at DESC,id DESC LIMIT 5
            ) recent ORDER BY recent.queued_at DESC,recent.id DESC
            """, ("pipeline", pipelineId));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            recent.Add(RunMapper.ToModel(reader));

        return recent;
    }

    /// <summary>Locks a run; true while a result may still be written to it, neither ended nor cancelled.</summary>
    internal static async Task<bool> LockForResultAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        CancellationToken ct)
    {
        await using NpgsqlCommand fence = connection.Command(transaction,
            """
            SELECT r.status IN ('queued','running') AND NOT r.is_cancellation_requested
            FROM scfd.runs r WHERE r.id=@run FOR NO KEY UPDATE
            """, ("run", runId));

        return await fence.ExecuteScalarAsync(ct) is true;
    }

    /// <summary>Sets the run's completion reason over any it had.</summary>
    internal static async Task SetCompletionReasonAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        RunReasonType reason,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            "UPDATE scfd.runs SET completion_reason_type=@reason WHERE id=@id", ct,
            ("id", runId), ("reason", SnakeCaseEnum<RunReasonType>.ToText(reason)));

    /// <summary>Sets the run's completion reason unless it has one.</summary>
    internal static async Task SetCompletionReasonIfNoneAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        RunReasonType reason,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            "UPDATE scfd.runs SET completion_reason_type=COALESCE(completion_reason_type,@reason) WHERE id=@id",
            ct, ("id", runId), ("reason", SnakeCaseEnum<RunReasonType>.ToText(reason)));

    /// <summary>Reads what a run saved and spent, and how long its claims worked, at most a lease each.</summary>
    internal static async Task<(int Saved, int Requests, long Bytes, TimeSpan Worked)> ReadSpendAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        DateTimeOffset now,
        TimeSpan lease,
        CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            SELECT captured+unchanged,requests,bytes,COALESCE((
                SELECT sum(upper(span)-lower(span)) FROM (
                  SELECT unnest(range_agg(tstzrange(a.started_at,
                    GREATEST(a.started_at,LEAST(COALESCE(a.finished_at,@now),a.started_at+@lease))))) AS span
                  FROM scfd.step_attempts a WHERE a.run_id=r.id) worked),interval '0')
            FROM scfd.runs r WHERE id=@id
            """, ("id", runId), ("now", now), ("lease", lease));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return (reader.GetInt32(0), reader.GetInt32(1), reader.GetInt64(2), reader.GetFieldValue<TimeSpan>(3));
    }

    /// <summary>Records one resource a claim used, as an estimate.</summary>
    internal static async Task AddResourceUsageAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        string resource,
        long units,
        DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            """
            INSERT INTO scfd.resource_usage(id,at,run_id,work_item_id,pipeline_id,tenant_id,host_key,lane,resource,units,source)
            VALUES (@id,@now,@run,@item,@pipeline,NULL,@host,@lane,@resource,@units,'estimate')
            """, ct, ("id", Guid.CreateVersion7(now)), ("now", now), ("run", claim.Item.RunId),
            ("item", claim.Item.WorkItemId), ("pipeline", claim.Item.PipelineId), ("host", claim.Item.HostKey),
            ("lane", claim.Item.Lane), ("resource", resource), ("units", units));

    /// <summary>Adds what a late result cost to its run, once, and writes nothing else.</summary>
    /// <remarks>The claim names its rows, so a second delivery finds them; a result that was kept ended its attempt.</remarks>
    internal static Task<int> AddLateCostAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        WorkClaim claim,
        FetchResourceUsage usage,
        DateTimeOffset now,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction,
            """
            WITH counted AS (
              INSERT INTO scfd.resource_usage(id,at,run_id,work_item_id,pipeline_id,host_key,lane,resource,units,usd_estimated,source)
              SELECT md5(@owner||' '||resource)::uuid,@now,@run,@item,@pipeline,@host,@lane,resource,units,cost,'estimate'
              FROM (VALUES ('requests',@requests::numeric,NULLIF(@cost,0)),('bytes',@bytes,NULL)) late(resource,units,cost)
              WHERE (units>0 OR cost>0) AND NOT EXISTS(SELECT 1 FROM scfd.step_attempts
                WHERE work_item_id=@item AND attempt=@attempt AND outcome NOT IN ('interrupted','cancelled'))
              ON CONFLICT (id) DO NOTHING RETURNING 1)
            UPDATE scfd.runs SET requests=requests+@requests,bytes=bytes+@bytes,cost_usd_est=cost_usd_est+@cost
            WHERE id=@run AND EXISTS(SELECT 1 FROM counted)
            """, ct, ("owner", claim.Owner), ("now", now), ("run", claim.Item.RunId), ("item", claim.Item.WorkItemId),
            ("pipeline", claim.Item.PipelineId), ("host", claim.Item.HostKey), ("lane", claim.Item.Lane), ("attempt", claim.Item.Attempt+1),
            ("requests", RequestsOf(usage)), ("bytes", usage.Bytes), ("cost", usage.EstimatedUsd));

    /// <summary>Returns a usage's requests as the run's column holds them.</summary>
    internal static int RequestsOf(FetchResourceUsage usage) => checked((int)Math.Min(usage.Requests, int.MaxValue));

    /// <summary>Blocks a run's queued and running work, closes its open attempts and sets why it ended.</summary>
    internal static async Task EndOpenWorkAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        string message,
        RunReasonType reason,
        DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.work_item SET state='blocked',finished_at=@now,last_error=@message,lease_owner=NULL,lease_until=NULL
              WHERE run_id=@run AND state IN ('queued','running');
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='interrupted',message=@ended,message_key=@endedKey,message_args=NULL
              WHERE run_id=@run AND finished_at IS NULL;
            UPDATE scfd.runs SET completion_reason_type=@reason WHERE id=@run
            """, ct, ("run", runId), ("now", now), ("message", message), ("ended", RunStepTexts.RunEnded.Text),
            ("endedKey", RunStepTexts.RunEnded.Key), ("reason", SnakeCaseEnum<RunReasonType>.ToText(reason)));

    /// <summary>Pauses a run until its provider's cooldown ends.</summary>
    internal static async Task PauseForCooldownAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid runId,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.runs SET status='paused',message=@message,message_key=@key,message_args=NULL WHERE id=@id
            """, ct, ("id", runId), ("message", RunStepTexts.CooldownPaused.Text), ("key", RunStepTexts.CooldownPaused.Key));

    /// <summary>Reads a pipeline's newest verdicts; null when one of the newest <c>count</c> is not failed.</summary>
    /// <returns>How many failed, the newest one's id and its fetch outcome.</returns>
    internal static async Task<(int Failed, Guid NewestId, string? NewestOutcome)?> ReadFailedStreakAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        DateTimeOffset? since,
        int count,
        CancellationToken ct)
    {
        Guid newest = Guid.Empty;
        string? reason = null;
        int seen = 0;
        await using NpgsqlCommand runs = connection.Command(transaction,
            $"""
            SELECT v.id,v.verdict,v.fetch_outcome_type FROM (
                SELECT r.id,r.queued_at,r.fetch_outcome_type,r.status,{RunSqlConstants.Verdict} AS verdict
                FROM scfd.runs r WHERE r.pipeline_id=@pipeline AND (@since::timestamptz IS NULL OR r.queued_at>=@since)
            ) v WHERE v.verdict<>'skip' ORDER BY v.queued_at DESC,v.id DESC LIMIT @after
            """, ("pipeline", pipelineId), ("since", since), ("after", count));
        await using NpgsqlDataReader reader = await runs.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (reader.GetString(1) != "failed")
                return null;

            if (seen++ == 0)
            {
                newest = reader.GetGuid(0);
                reason = reader.IsDBNull(2) ? null : reader.GetString(2);
            }
        }

        return (seen, newest, reason);
    }

    /// <summary>Counts a pipeline's failed runs in a row, newest first, up to the highest threshold.</summary>
    internal static async Task<int> CountFailedInARowAsync(
        NpgsqlConnection connection,
        Guid pipelineId,
        DateTimeOffset? since,
        CancellationToken ct)
    {
        int failures = 0;
        await using NpgsqlCommand runs = connection.Command(null,
            $"""
            SELECT v.verdict FROM (
                SELECT r.queued_at,r.id,{RunSqlConstants.Verdict} AS verdict
                FROM scfd.runs r WHERE r.pipeline_id=@pipeline AND (@since::timestamptz IS NULL OR r.queued_at>=@since)
            ) v WHERE v.verdict<>'skip' ORDER BY v.queued_at DESC,v.id DESC LIMIT {PipelineAutoOff.MaxAfter}
            """, ("pipeline", pipelineId), ("since", since));
        await using NpgsqlDataReader reader = await runs.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct) && reader.GetString(0) == "failed")
            failures++;

        return failures;
    }
}
