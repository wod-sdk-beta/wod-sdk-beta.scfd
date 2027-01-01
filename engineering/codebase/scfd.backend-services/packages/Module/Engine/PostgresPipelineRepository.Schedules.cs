using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

internal static partial class PostgresPipelineRepository
{
    /// <summary>Holds the work kinds that count and turn off, as the SQL list the verb's five kinds spell.</summary>
    private const string Kinds = "'capture','check','refresh','post_preview_capture','post_follow_up_capture'";

    /// <summary>Locks up to 100 due schedules of the eligible sources, the longest due first, and reads them.</summary>
    internal static async Task<List<(
        Guid Id,
        Guid PipelineId,
        DateTimeOffset? Due,
        string Kind
    )>> LockDueSchedulesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid[] eligible,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var candidates = new List<(Guid Id, Guid PipelineId, DateTimeOffset? Due, string Kind)>();
        await using NpgsqlCommand query = connection.Command(transaction,
            $"""
            SELECT s.id,s.pipeline_id,s.next_due_at,s.type FROM scfd.schedules s
            JOIN scfd.pipelines p ON p.id=s.pipeline_id JOIN scfd.content_source_settings src ON src.content_source_id=p.content_source_id
            WHERE s.is_enabled AND s.mode_type<>'manual' AND p.status='active' AND src.status='active'
              AND s.stage_options->>'isDisabled' IS DISTINCT FROM 'true'
              AND (s.type<>'capture' OR NOT EXISTS (
                  SELECT 1 FROM scfd.schedules staged WHERE staged.pipeline_id=s.pipeline_id
                    AND staged.type IN ('post_preview_capture','post_follow_up_capture') AND staged.is_enabled AND staged.mode_type<>'manual'
                    AND staged.stage_options->>'isDisabled' IS DISTINCT FROM 'true'))
              AND p.content_source_id=ANY(@eligible)
              AND NOT {CatalogGate.Off("src")} AND (s.next_due_at IS NULL OR s.next_due_at<=@now)
            ORDER BY s.next_due_at NULLS FIRST,s.id LIMIT 100
            FOR NO KEY UPDATE OF s SKIP LOCKED
            """, ("now", now), ("eligible", eligible));
        await using NpgsqlDataReader reader = await query.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            candidates.Add((reader.GetGuid(0), reader.GetGuid(1), reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                reader.GetString(3)));

        return candidates;
    }

    /// <summary>Moves a schedule's next slot.</summary>
    internal static async Task SetNextDueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid scheduleId,
        DateTimeOffset next,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            "UPDATE scfd.schedules SET next_due_at=@next WHERE id=@id", ct, ("id", scheduleId), ("next", next));
    }

    /// <summary>Turns a schedule off.</summary>
    internal static async Task DisableScheduleAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid scheduleId,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            "UPDATE scfd.schedules SET is_enabled=false WHERE id=@id", ct, ("id", scheduleId));
    }

    /// <summary>Moves a schedule past its slot, stamping it as queued when the slot inserted a run.</summary>
    internal static async Task PassSlotAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid scheduleId,
        DateTimeOffset? next,
        bool isQueued,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            "UPDATE scfd.schedules SET next_due_at=@next,last_queued_at=CASE WHEN @ran THEN @now ELSE last_queued_at END WHERE id=@id",
            ct, ("id", scheduleId), ("next", next), ("ran", isQueued), ("now", now));
    }

    /// <summary>Turns off a pipeline's live collecting schedules and returns their stored kinds.</summary>
    internal static async Task<List<string>> TurnOffCollectingAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        CancellationToken ct)
    {
        var kinds = new List<string>();
        await using NpgsqlCommand off = connection.Command(transaction,
            $"""
            UPDATE scfd.schedules SET is_enabled=false,next_due_at=NULL
            WHERE pipeline_id=@pipeline AND type IN ({Kinds}) AND is_enabled AND mode_type<>'manual'
              AND stage_options->>'isDisabled' IS DISTINCT FROM 'true' RETURNING type
            """, ("pipeline", pipelineId));
        await using NpgsqlDataReader reader = await off.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            kinds.Add(reader.GetString(0));

        return kinds;
    }

    /// <summary>Reads whether a processing row already holds settings or an "off", and whether it is disabled.</summary>
    /// <remarks>A named <paramref name="disabled"/> answers for the stored row.</remarks>
    internal static async Task<(bool IsKept, bool IsDisabled)> ReadProcessingRowAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        WorkType type,
        bool? disabled,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT EXISTS (SELECT 1 FROM scfd.schedules
                       WHERE pipeline_id=@pipeline AND type=@kind AND (stage_options IS NOT NULL OR turned_off_at IS NOT NULL)),
                   COALESCE(@disabled::boolean, (SELECT stage_options->>'isDisabled'='true'
                       FROM scfd.schedules WHERE pipeline_id=@pipeline AND type=@kind), false)
            """, ("pipeline", pipelineId), ("kind", SnakeCaseEnum<WorkType>.ToText(type)), ("disabled", disabled));
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return (reader.GetBoolean(0), reader.GetBoolean(1));
    }

    /// <summary>Reads the same of a capture stage's row, and whether a live capture schedule stands beside it.</summary>
    /// <remarks>A named <paramref name="disabled"/> answers for the stored row.</remarks>
    internal static async Task<(bool IsKept, bool IsDisabled, bool HasLiveCapture)> ReadStageRowAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        WorkType type,
        bool? disabled,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT EXISTS (SELECT 1 FROM scfd.schedules
                       WHERE pipeline_id=@pipeline AND type=@kind AND (stage_options IS NOT NULL OR turned_off_at IS NOT NULL)),
                   COALESCE(@disabled::boolean, (SELECT stage_options->>'isDisabled'='true'
                       FROM scfd.schedules WHERE pipeline_id=@pipeline AND type=@kind), false),
                   EXISTS (SELECT 1 FROM scfd.schedules
                       WHERE pipeline_id=@pipeline AND type='capture' AND is_enabled AND mode_type<>'manual')
            """, ("pipeline", pipelineId), ("kind", SnakeCaseEnum<WorkType>.ToText(type)), ("disabled", disabled));
        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        return (reader.GetBoolean(0), reader.GetBoolean(1), reader.GetBoolean(2));
    }

    /// <summary>Creates or updates one stage's schedule row; returns the rows written.</summary>
    /// <remarks>A seed writes only a row without stage settings that no operator turned off.</remarks>
    internal static async Task<int> UpsertStageAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        ScheduleDeclaration schedule,
        bool seedOnly,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return await connection.ExecuteAsync(transaction, """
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
            """, ct, ("id", Guid.CreateVersion7(now)), ("pipeline", pipelineId),
            ("kind", SnakeCaseEnum<WorkType>.ToText(schedule.Type)), ("mode", SnakeCaseEnum<ScheduleModeType>.ToText(schedule.ModeType)),
            ("every", schedule.Every), ("max", schedule.MaxEvery), ("cron", schedule.Cron?.Trim()), ("zone", schedule.TimeZone),
            ("start", schedule.Window?.Start), ("end", schedule.Window?.End), ("enabled", schedule.IsEnabled), ("now", now),
            ("off", schedule.IsEnabled || seedOnly ? null : now),
            ("stage", StoreJson.Write(schedule.Stage)), ("seed", seedOnly));
    }

    /// <summary>Reads whether the scheduler would run the row: enabled, not manual, not stage-disabled.</summary>
    internal static async Task<bool> IsScheduleLiveAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid pipelineId,
        WorkType type,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT EXISTS (SELECT 1 FROM scfd.schedules WHERE pipeline_id=@pipeline AND type=@kind AND is_enabled AND mode_type<>'manual'
                AND stage_options->>'isDisabled' IS DISTINCT FROM 'true')
            """, ("pipeline", pipelineId), ("kind", SnakeCaseEnum<WorkType>.ToText(type)));

        return await command.ExecuteScalarAsync(ct) is true;
    }
}
