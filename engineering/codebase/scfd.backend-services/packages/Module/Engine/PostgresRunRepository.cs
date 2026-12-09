using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL over a run and its work: <c>scfd.runs</c>, <c>scfd.work_item</c> and <c>scfd.step_attempts</c>.</summary>
internal static class PostgresRunRepository
{
    /// <summary>Holds one keyset page of a source's runs, one more than <c>@take</c> asked for so the extra row tells a next
    /// page exists. Each pipeline reads its own newest runs through <c>ix_runs_pipeline_keyset</c>, so a page costs
    /// at most <c>@take</c> rows per pipeline whatever the history's length.</summary>
    internal static readonly string PostSourceRunPageSql = PostSourceRunPage(ranged: false);

    /// <summary>Holds the same page of the runs that finished in <c>[@from, @to)</c>; either end may be null.
    /// <c>ix_runs_pipeline_finished</c> serves the range per pipeline.</summary>
    internal static readonly string PostSourceRunRangePageSql = PostSourceRunPage(ranged: true);

    /// <summary>Holds the range predicate of <see cref="PostSourceRunQuery.From"/> and <see cref="PostSourceRunQuery.To"/> on
    /// <c>finished_at</c>, the column the summary's activity grid buckets its days by; an active run has none and drops out.</summary>
    private const string RunRangeSql =
        "finished_at >= coalesce(@from::timestamptz, '-infinity'::timestamptz) AND finished_at < coalesce(@to::timestamptz, 'infinity'::timestamptz)";

    /// <summary>Counts a source's runs that finished in <c>[@from, @to)</c> under the page's pipeline and attention filters:
    /// a ranged page's total. <c>ix_runs_pipeline_finished</c> answers it, its included status and reason deciding
    /// attention.</summary>
    internal static readonly string PostSourceRunRangeCountSql = $"""
        SELECT coalesce(sum(c.n), 0)::int
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT count(*) AS n
            FROM scfd.runs
            WHERE pipeline_id = p.id AND {RunRangeSql}
              AND (@attention::boolean IS NULL OR {RunSqlConstants.NeedsAttention} = @attention::boolean)) c
        WHERE p.post_source_id = @source AND (@pipeline::uuid IS NULL OR p.id = @pipeline::uuid)
        """;

    private static string PostSourceRunPage(bool ranged) => $"""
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
        WHERE p.post_source_id = @source AND (@pipeline::uuid IS NULL OR p.id = @pipeline::uuid)
        ORDER BY r.queued_at DESC, r.id DESC
        LIMIT @take
        """;

    /// <summary>Holds the source's runs counted per pipeline over the whole history; a pipeline without runs counts zero.</summary>
    internal static readonly string PostSourceRunCountsSql = $"""
        SELECT p.id, c.total, c.attention
        FROM scfd.pipelines p
        CROSS JOIN LATERAL (
            SELECT count(*)::int AS total, (count(*) FILTER (WHERE {RunSqlConstants.NeedsAttention}))::int AS attention
            FROM scfd.runs WHERE pipeline_id = p.id) c
        WHERE p.post_source_id = @source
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

    /// <summary>Reads a pipeline's newest runs, newest first.</summary>
    internal static async Task<List<RunModel>> ListAsync(NpgsqlConnection connection, Guid pipelineId, int limit, CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null,
            $"""
            SELECT {RunSqlConstants.Columns}
            FROM scfd.runs
            WHERE pipeline_id=@id
            ORDER BY queued_at DESC,id DESC
            LIMIT @limit
            """,
            ("id", pipelineId), ("limit", limit));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        var runs = new List<RunModel>();
        while (await reader.ReadAsync(ct))
            runs.Add(RunMapper.ToModel(reader));

        return runs;
    }

    /// <summary>Reads the source's runs counted per pipeline over the whole history.</summary>
    internal static async Task<List<PostSourceRunPipelineCount>> ReadPostSourceCountsAsync(NpgsqlConnection connection, Guid postSourceId,
        CancellationToken ct)
    {
        var pipelines = new List<PostSourceRunPipelineCount>();
        await using NpgsqlCommand command = connection.Command(null, PostSourceRunCountsSql, ("source", postSourceId));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            pipelines.Add(new PostSourceRunPipelineCount(reader.GetGuid(0), reader.GetInt32(1), reader.GetInt32(2)));

        return pipelines;
    }

    /// <summary>Reads one keyset page of a source's runs, <paramref name="take"/> rows at most; <paramref name="ranged"/> picks
    /// the runs that finished in <c>[from, to)</c>.</summary>
    internal static async Task<List<RunModel>> ReadPostSourcePageAsync(NpgsqlConnection connection, Guid postSourceId, PostSourceRunQuery query,
        bool ranged, (DateTimeOffset QueuedAt, Guid Id)? after, int take, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        var runs = new List<RunModel>(take);
        await using NpgsqlCommand command = connection.Command(null, ranged ? PostSourceRunRangePageSql : PostSourceRunPageSql,
            ("source", postSourceId), ("pipeline", query.PipelineId), ("attention", query.IsAttentionNeeded),
            ("queued", after?.QueuedAt), ("after", after?.Id), ("take", take), ("from", from), ("to", to));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            runs.Add(RunMapper.ToModel(reader));

        return runs;
    }

    /// <summary>Counts a source's runs that finished in <c>[from, to)</c> under the query's pipeline and attention filters.</summary>
    internal static async Task<int> CountPostSourceRangeAsync(NpgsqlConnection connection, Guid postSourceId, PostSourceRunQuery query,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null, PostSourceRunRangeCountSql, ("source", postSourceId),
            ("pipeline", query.PipelineId), ("attention", query.IsAttentionNeeded), ("from", from), ("to", to));

        return (int)(await command.ExecuteScalarAsync(ct))!;
    }

    /// <summary>Takes the scheduler's advisory lock until the transaction ends, so a run queues one at a time against the scheduler.</summary>
    internal static async Task LockSchedulerAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken ct) =>
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, ct);

    /// <summary>Reads whether the run belongs to a pipeline of the source.</summary>
    internal static async Task<bool> IsRunOfPostSourceAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid runId, Guid postSourceId,
        CancellationToken ct) =>
        await connection.ScalarAsync(transaction,
            "SELECT 1 FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id WHERE r.id=@run AND p.post_source_id=@source", ct,
            ("run", runId), ("source", postSourceId)) is not null;

    /// <summary>Cancels a run that has not finished, blocks its queued and running work and closes its open attempts.</summary>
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
