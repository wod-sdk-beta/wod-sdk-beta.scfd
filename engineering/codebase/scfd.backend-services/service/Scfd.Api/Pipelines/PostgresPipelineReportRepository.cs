using System.Data;
using Npgsql;
using NpgsqlTypes;
using Scfd.Api.Pipelines.Models;

namespace Scfd.Api.Pipelines;

/// <summary>Holds the read SQL of the <c>pipelines</c> verb's reports: the active runs, the hosts' pauses and the runs of the last
/// day (<c>scfd.runs</c>, <c>scfd.work_item</c>, <c>scfd.host_state</c>), each read in one read-only snapshot.</summary>
internal static class PostgresPipelineReportRepository
{
    private const string ActiveSql = """
        SELECT id,pipeline_id,type,status,trigger_type,queued_at,started_at
        FROM scfd.runs WHERE status IN ('queued','running','paused')
        ORDER BY queued_at,id
        """;

    private const string HostStateSql = """
        SELECT host_key,paused_until,retry_after_until,pause_reason FROM scfd.host_state WHERE host_key = ANY(@hosts)
        """;

    /// <summary>Tells, per host lane of the work items, whether any item the claim could take belongs to a run whose kind
    /// the host's pause and Retry-After hold: every kind but Post Content Processing, the claim's own test of <c>runs.kind</c>. Only
    /// claimable items count, by the claim's own state test (queued, or running past its lease), so finished items hold no lane.</summary>
    private const string HostHeldLanesSql = """
        SELECT w.host_key,w.lane,bool_or(r.type<>'post_content_processing')
        FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id
        WHERE w.host_key = ANY(@hosts)
          AND (w.state='queued' OR (w.state='running' AND w.lease_until<=@now))
        GROUP BY w.host_key,w.lane
        """;

    private const string Last24hSql = """
        SELECT type,count(*),COALESCE(sum(requests),0)::bigint,COALESCE(sum(bytes),0)::bigint
        FROM scfd.runs WHERE pipeline_id=@pipeline AND COALESCE(started_at,queued_at)>=@since
        GROUP BY type ORDER BY type
        """;

    /// <summary>Reads every queued, running and paused run, oldest first, in one read-only query.</summary>
    /// <param name="dataSource">The store.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The active runs.</returns>
    internal static async Task<IReadOnlyList<ActiveRunModel>> ReadActiveAsync(NpgsqlDataSource dataSource, CancellationToken ct)
    {
        var runs = new List<ActiveRunModel>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await BeginReadOnlyAsync(connection, ct);
        await using var command = new NpgsqlCommand(ActiveSql, connection, transaction);
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            runs.Add(new ActiveRunModel
            {
                RunId = reader.GetGuid(0), PipelineId = reader.GetGuid(1), Type = reader.GetString(2), Status = reader.GetString(3),
                TriggerType = reader.GetString(4), QueuedAt = reader.GetFieldValue<DateTimeOffset>(5),
                StartedAt = reader.IsDBNull(6) ? null : reader.GetFieldValue<DateTimeOffset>(6),
            });

        return runs;
    }

    /// <summary>Reads, in one read-only snapshot, the pause of each given host and which of its lanes hold work the host's pause
    /// reaches.</summary>
    /// <param name="dataSource">The store.</param>
    /// <param name="hostKeys">The hosts to read.</param>
    /// <param name="now">The time a running item's lease is judged against.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The pause of each host that has a row, and per lane whether it holds work of a kind the host's pause reaches.</returns>
    internal static async Task<(Dictionary<string, HostStateModel> States, Dictionary<(string Host, string Lane), bool> HeldByLane)> ReadHostsAsync(
        NpgsqlDataSource dataSource, string[] hostKeys, DateTimeOffset now, CancellationToken ct)
    {
        var states = new Dictionary<string, HostStateModel>(StringComparer.Ordinal);
        var heldByLane = new Dictionary<(string Host, string Lane), bool>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await BeginReadOnlyAsync(connection, ct);
        await using (var command = new NpgsqlCommand(HostStateSql, connection, transaction))
        {
            command.Parameters.AddWithValue("hosts", hostKeys);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                states[reader.GetString(0)] = new HostStateModel
                {
                    PausedUntil = reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1),
                    RetryAfterUntil = reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                    ReasonType = reader.IsDBNull(3) ? null : reader.GetString(3),
                };
        }

        await using (var command = new NpgsqlCommand(HostHeldLanesSql, connection, transaction))
        {
            command.Parameters.AddWithValue("hosts", hostKeys);
            command.Parameters.AddWithValue("now", now);
            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
                heldByLane[(reader.GetString(0), reader.GetString(1))] = reader.GetBoolean(2);
        }

        return (states, heldByLane);
    }

    /// <summary>Reads what the pipeline's runs of the last 24 hours (by start, or by queueing when never started) used, per work
    /// kind, in one read-only query.</summary>
    /// <param name="dataSource">The store.</param>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="since">The start of the window.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The totals per work kind, by kind name.</returns>
    internal static async Task<IReadOnlyList<RunKindTotalsModel>> ReadLast24hAsync(NpgsqlDataSource dataSource, Guid pipelineId, DateTime since,
        CancellationToken ct)
    {
        var kinds = new List<RunKindTotalsModel>();
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await BeginReadOnlyAsync(connection, ct);
        await using var command = new NpgsqlCommand(Last24hSql, connection, transaction);
        command.Parameters.AddWithValue("pipeline", pipelineId);
        command.Parameters.Add(new NpgsqlParameter("since", NpgsqlDbType.TimestampTz) { Value = since });
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            kinds.Add(new RunKindTotalsModel
            {
                Type = reader.GetString(0), Runs = reader.GetInt64(1), Requests = reader.GetInt64(2), Bytes = reader.GetInt64(3),
            });

        return kinds;
    }

    private static async Task<NpgsqlTransaction> BeginReadOnlyAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await using var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", connection, transaction);
        await readOnly.ExecuteNonQueryAsync(ct);

        return transaction;
    }
}
