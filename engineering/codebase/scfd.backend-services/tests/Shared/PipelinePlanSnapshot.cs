using Npgsql;

namespace Scfd.Tests.Shared;

/// <summary>Reads the pipelines and schedules of a test database as text two databases can be compared by.</summary>
public static class PipelinePlanSnapshot
{
    private const string Schedules = """
        (SELECT string_agg(concat_ws(' ', s.type, s.mode_type, s.every_interval, s.max_interval, s.cron, s.time_zone, s.window_start,
            s.window_end, s.is_enabled), '; ' ORDER BY s.type) FROM scfd.schedules s WHERE s.pipeline_id = p.id)
        """;

    private const string Plans = $"""
        SELECT coalesce(string_agg(concat_ws(' | ', c.key, coalesce(p.target_key, '-'), p.plan::text, p.name, p.scope_key, p.scope::text,
            p.limits::text, p.status, {Schedules}), E'\n' ORDER BY c.key, p.scope_key), '')
        FROM scfd.pipelines p JOIN scfd.content_sources c ON c.id = p.content_source_id
        """;

    private const string Rows = """
        SELECT coalesce(string_agg(line, E'\n' ORDER BY line), '') FROM (
            SELECT 'pipeline ' || p.xmin::text || ' ' || row_to_json(p)::text AS line FROM scfd.pipelines p
            UNION ALL SELECT 'schedule ' || s.xmin::text || ' ' || row_to_json(s)::text FROM scfd.schedules s) AS stored
        """;

    /// <summary>Reads every pipeline as one line: source, target, plan, values and cadence; no id, no time.</summary>
    /// <param name="connectionString">The test database.</param>
    public static Task<string> PlansAsync(string connectionString)
    {
        return ReadAsync(connectionString, Plans);
    }

    /// <summary>Reads every pipeline and schedule row with its <c>xmin</c>, so a rewrite shows.</summary>
    /// <param name="connectionString">The test database.</param>
    public static Task<string> RowsAsync(string connectionString)
    {
        return ReadAsync(connectionString, Rows);
    }

    private static async Task<string> ReadAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return (string)(await command.ExecuteScalarAsync())!;
    }
}
