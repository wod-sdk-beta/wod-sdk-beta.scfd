using Microsoft.EntityFrameworkCore;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Accesses pipelines and their schedules.</summary>
internal static partial class PostgresPipelineRepository
{
    /// <summary>Pauses or resumes a pipeline for the operator; returns the rows changed, zero when refused.</summary>
    internal static async Task<int> SetPausedAsync(
        NpgsqlConnection connection,
        Guid pipelineId,
        bool isPaused,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return await connection.ExecuteAsync(null,
            $"""
            UPDATE scfd.pipelines p SET status=@state,pause_reason_type=@reason,state_since=@now
            FROM scfd.content_source_settings s WHERE p.id=@id AND s.content_source_id=p.content_source_id
              AND (p.status='active' OR (p.status='paused' AND p.pause_reason_type='operator'))
              AND (@paused OR (s.status='active' AND NOT {CatalogGate.ContentSourceOff}))
            """, ct, ("id", pipelineId), ("paused", isPaused), ("state", isPaused ? "paused" : "active"),
            ("reason", isPaused ? "operator" : null), ("now", now));
    }

    /// <summary>Locks a pipeline's row for a queueing and reads its selection; not active for a missing one.</summary>
    internal static async Task<(bool IsActive, PipelineTargetSelection? Selection)> LockForQueueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        CancellationToken ct)
    {
        // No key lock: a tick locks one pipeline after another, and an import holds the keys of several at once.
        await using NpgsqlCommand gate = connection.Command(transaction,
            "SELECT status, plan->'selection' FROM scfd.pipelines WHERE id = @id FOR NO KEY UPDATE", ("id", pipelineId));
        await using NpgsqlDataReader reader = await gate.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct) || reader.GetString(0) != "active")
            return (false, null);

        return (true, reader.IsDBNull(1) ? null
            : StoreJson.Deserialize<PipelineTargetSelection>(reader, 1, JsonOptionsConstants.Default));
    }

    /// <summary>Reads the one pipeline of a source key and section url; null when none or more than one has them.</summary>
    internal static async Task<Guid?> ReadIdBySectionAsync(
        NpgsqlConnection connection,
        string contentSourceKey,
        string? sectionUrl,
        CancellationToken ct)
    {
        await using var command = connection.Command(null, """
            SELECT p.id FROM scfd.pipelines p JOIN scfd.content_sources s ON s.id=p.content_source_id
            WHERE s.key=@source AND (p.scope->>'url') IS NOT DISTINCT FROM @url::text
            LIMIT 2
            """, ("source", contentSourceKey), ("url", sectionUrl));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        Guid id = reader.GetGuid(0);

        return await reader.ReadAsync(ct) ? null : id;
    }

    /// <summary>Locks a pipeline's row and reads its own threshold and count start; null without the row.</summary>
    internal static async Task<(int? After, DateTimeOffset? Since)?> LockAutoOffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        CancellationToken ct)
    {
        await using NpgsqlCommand lockRow = connection.Command(transaction,
            "SELECT auto_off_after,failures_since FROM scfd.pipelines WHERE id=@pipeline FOR NO KEY UPDATE", ("pipeline", pipelineId));
        await using NpgsqlDataReader reader = await lockRow.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        return (reader.IsDBNull(0) ? null : reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1));
    }

    /// <summary>Reads a pipeline's threshold, count start and turn-off record; null without the row.</summary>
    internal static async Task<(int? After, DateTimeOffset? Since, PipelineAutoOffModel? Off)?> ReadAutoOffAsync(
        NpgsqlConnection connection,
        Guid pipelineId,
        CancellationToken ct)
    {
        await using NpgsqlCommand row = connection.Command(null,
            """
            SELECT auto_off_after,failures_since,auto_off_at,auto_off_run_id,auto_off_failures,auto_off_reason
            FROM scfd.pipelines WHERE id=@pipeline
            """, ("pipeline", pipelineId));
        await using NpgsqlDataReader reader = await row.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        int? own = reader.IsDBNull(0) ? null : reader.GetInt32(0);
        DateTimeOffset? since = reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1);
        PipelineAutoOffModel? record = null;
        if (!reader.IsDBNull(2) && !reader.IsDBNull(3))
            record = new PipelineAutoOffModel
            {
                AtUtc = reader.GetFieldValue<DateTimeOffset>(2), RunId = reader.GetGuid(3),
                Failures = reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                ReasonType = reader.IsDBNull(5) ? null : SnakeCaseEnum<FetchOutcomeType>.ReadStored(reader.GetString(5)),
            };

        return (own, since, record);
    }

    /// <summary>Records on the pipeline that its schedules were turned off, and by which failed run.</summary>
    internal static async Task RecordAutoOffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        Guid runId,
        int failures,
        string? reason,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.pipelines SET auto_off_at=@now,auto_off_run_id=@run,auto_off_failures=@failures,auto_off_reason=@reason
            WHERE id=@pipeline
            """, ct, ("now", now), ("run", runId), ("failures", failures), ("reason", reason), ("pipeline", pipelineId));
    }

    /// <summary>Starts the failure count again and clears the turn-off record, in the caller's transaction.</summary>
    /// <remarks>Runs queued before <paramref name="now"/> never count; the caller holds the scheduler lock.</remarks>
    internal static Task ResumeAutoOffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.pipelines SET failures_since=@now,auto_off_at=NULL,auto_off_run_id=NULL,auto_off_failures=NULL,auto_off_reason=NULL
            WHERE id=@pipeline
            """, ct, ("now", now), ("pipeline", pipelineId));
    }

    /// <summary>Sets the pipeline's own threshold; returns the rows changed, zero for an unknown pipeline.</summary>
    internal static async Task<int> SetAutoOffAfterAsync(
        NpgsqlConnection connection,
        Guid pipelineId,
        int? after,
        CancellationToken ct)
    {
        return await connection.ExecuteAsync(null, "UPDATE scfd.pipelines SET auto_off_after=@after WHERE id=@pipeline",
            ct,
            ("after", after), ("pipeline", pipelineId));
    }

    /// <summary>Locks a pipeline's row and reads it, in the context's transaction; null without the row.</summary>
    /// <remarks>No key lock: a completing item holds a key share of this row until it commits.</remarks>
    internal static Task<PipelineEntity?> GetByIdForUpdateAsync(
        ScfdDbContext db,
        Guid pipelineId,
        bool isTracked,
        CancellationToken ct)
    {
        var rows = RelationalQueryableExtensions.FromSql(db.Pipelines,
            $"SELECT * FROM scfd.pipelines WHERE id = {pipelineId} FOR NO KEY UPDATE");

        return (isTracked ? rows : rows.AsNoTracking()).SingleOrDefaultAsync(ct);
    }

    /// <summary>Locks the rows of a source's pipelines in id order and reads them, tracked.</summary>
    /// <remarks>No key lock: a completing item holds a key share of its pipeline's row.</remarks>
    internal static Task<List<PipelineEntity>> GetAllByContentSourceForUpdateAsync(
        ScfdDbContext db,
        Guid contentSourceId,
        CancellationToken ct)
    {
        return RelationalQueryableExtensions.FromSql(db.Pipelines,
            $"SELECT * FROM scfd.pipelines WHERE content_source_id = {contentSourceId} ORDER BY id FOR NO KEY UPDATE").ToListAsync(ct);
    }

    /// <summary>Gives each pipeline its own id as its scope key, which frees its address for another row.</summary>
    /// <remarks>Rows are saved one by one: each that moves leaves its address first, so the next may take it.</remarks>
    internal static Task<int> ReleaseScopeKeyRangeAsync(
        ScfdDbContext db,
        Guid[] pipelineIds,
        CancellationToken ct)
    {
        return db.Database.ExecuteSqlAsync($"UPDATE scfd.pipelines SET scope_key = id::text WHERE id = ANY({pipelineIds})", ct);
    }
}
