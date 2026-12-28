using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL over <c>scfd.runs</c>, <c>scfd.work_item</c> and <c>scfd.step_attempts</c>.</summary>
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
    internal static async Task<RunModel?> ReadAsync(NpgsqlConnection connection, Guid runId, CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null,
            $"SELECT {RunSqlConstants.Columns} FROM scfd.runs WHERE id=@id", ("id", runId));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);

        return await reader.ReadAsync(ct) ? RunMapper.ToModel(reader) : null;
    }

    /// <summary>Reads each pipeline's newest runs, newest first over all, and the ids of the pipelines read.</summary>
    internal static async Task<(List<RunModel> Runs, HashSet<Guid> PipelineIds)> ListAsync(NpgsqlConnection connection, Guid[] pipelineIds,
        int limit, CancellationToken ct)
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
    internal static async Task<List<ContentSourceRunPipelineCount>> ReadContentSourceCountsAsync(NpgsqlConnection connection, Guid contentSourceId,
        CancellationToken ct)
    {
        return await connection.ListAsync(null, ContentSourceRunCountsSql, reader => new ContentSourceRunPipelineCount(reader.GetGuid(0), reader.GetInt32(1), reader.GetInt32(2)), ct, ("source", contentSourceId));
    }

    /// <summary>Reads one keyset page of a source's runs, optionally those finished in <c>[from, to)</c>.</summary>
    internal static async Task<List<RunModel>> ReadContentSourcePageAsync(NpgsqlConnection connection, Guid contentSourceId, ContentSourceRunQuery query,
        bool ranged, (DateTimeOffset QueuedAt, Guid Id)? after, int take, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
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
    internal static async Task<int> CountContentSourceRangeAsync(NpgsqlConnection connection, Guid contentSourceId, ContentSourceRunQuery query,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null, ContentSourceRunRangeCountSql, ("source", contentSourceId),
            ("pipeline", query.PipelineId), ("attention", query.IsAttentionNeeded), ("from", from), ("to", to));

        return (int)(await command.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Reads the listings a run's items were queued for and what became of each; null when none is recorded.</summary>
    /// <remarks>The run's category describes its own listing alone; another listing keeps its address.</remarks>
    internal static async Task<IReadOnlyList<RunSectionModel>?> ReadSectionsAsync(NpgsqlConnection connection, Guid runId,
        CancellationToken ct)
    {
        List<RunSectionModel> sections = await connection.ListAsync(null, $"""
            SELECT w.section_url,c.id,r.status IN ('queued','running','paused'),r.type,r.completion_reason_type,
                count(*) FILTER (WHERE w.state IN ('queued','running')),count(*) FILTER (WHERE w.state IN ('done','gone')),
                count(*) FILTER (WHERE w.state NOT IN ('done','gone')),bool_or(w.attempts>0),
                array_agg(w.outcome ORDER BY w.finished_at DESC,w.id) FILTER (WHERE w.state NOT IN ('done','gone') AND w.outcome IS NOT NULL)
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
        FetchOutcomeType? refusal = outcomes.Where(WorkCompletion.IsRefusal).Select(outcome => (FetchOutcomeType?)outcome).FirstOrDefault();
        // A walk queues its pages as it goes, so a limit can cut it with every queued item read. A follow-up queues all at once.
        bool isWalkCut = reader.GetString(3) != SnakeCaseEnum<WorkType>.ToText(WorkType.PostFollowUpCapture)
            && reason is not (null or RunReasonType.Exhausted or RunReasonType.NoItems or RunReasonType.DetailFailures);

        RunSectionStatus status = isActive && open > 0 ? RunSectionStatus.Pending
            : !reader.GetBoolean(8) ? RunSectionStatus.NotReached
            : read == 0 && refusal is not null ? RunSectionStatus.Refused
            : unread > 0 || isWalkCut ? RunSectionStatus.Stopped
            : RunSectionStatus.Read;
        bool isShort = status is RunSectionStatus.Stopped or RunSectionStatus.Refused or RunSectionStatus.NotReached;

        return new RunSectionModel
        {
            Url = reader.GetString(0), CategoryId = reader.IsDBNull(1) ? null : reader.GetGuid(1), Status = status,
            StopReasonType = isShort ? reason : null,
            FetchOutcomeType = isShort ? refusal ?? outcomes.Select(outcome => (FetchOutcomeType?)outcome).FirstOrDefault() : null,
        };
    }

    /// <summary>Takes the scheduler's advisory lock until the transaction ends.</summary>
    internal static async Task LockSchedulerAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, ct);

    /// <summary>Reads whether the run belongs to a pipeline of the source.</summary>
    internal static async Task<bool> IsRunOfContentSourceAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid runId, Guid contentSourceId,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id WHERE r.id=@run AND p.content_source_id=@source", ct,
            ("run", runId), ("source", contentSourceId)) is not null;

    /// <summary>Finishes a run that has no work left; returns its auto-off verdict, or null while work is left.</summary>
    /// <remarks>The one place that tells failed from partial, whether the work ran out or something ended the run.</remarks>
    internal static async Task<string?> FinishAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid runId, DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            $"""
            UPDATE scfd.runs r SET status=CASE WHEN failed>0 AND NOT ({RunSqlConstants.HasResult}) THEN 'failed'
                WHEN failed>0 OR completion_reason_type IS NOT NULL THEN 'partial' ELSE 'completed' END,
              completion_reason_type=coalesce(completion_reason_type,CASE WHEN failed=0 THEN @exhausted ELSE @detailFailures END),
              started_at=coalesce(started_at,@now),finished_at=@now
            WHERE r.id=@run AND NOT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND state IN ('queued','running'))
            RETURNING {PipelineAutoOff.Verdict}
            """, ct, ("run", runId), ("now", now), ("exhausted", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.Exhausted)),
            ("detailFailures", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.DetailFailures))) as string;

    /// <summary>Cancels an unfinished run, blocks its queued and running work and closes its open attempts.</summary>
    internal static async Task CancelAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid runId, DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.runs SET status='cancelled',is_cancellation_requested=true,finished_at=@now,completion_reason_type='cancelled'
            WHERE id=@id AND status IN ('queued','running','paused');
            UPDATE scfd.work_item SET state='blocked',lease_owner=NULL,lease_until=NULL,finished_at=@now,last_error='Run cancelled'
            WHERE run_id=@id AND state IN ('queued','running');
            UPDATE scfd.step_attempts SET finished_at=@now,outcome='cancelled',message='Run cancelled'
            WHERE run_id=@id AND finished_at IS NULL
            """, ct, ("id", runId), ("now", now));
}
