using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL over <c>scfd.host_lane</c> and the reading pace in <c>scfd.host_state</c>.</summary>
internal static class PostgresHostRepository
{
    /// <summary>Holds the read of the host lanes; a count reads one open state, never the finished work.</summary>
    internal const string LanesSql = """
        SELECT l.host_key,l.lane,l.paused_until,l.consecutive_failures,l.last_challenge_type,
          COALESCE(queued.items,0),COALESCE(running.items,0)
        FROM scfd.host_lane l
        LEFT JOIN (SELECT host_key,lane,count(*)::int AS items FROM scfd.work_item WHERE state='queued' GROUP BY host_key,lane) queued
          ON queued.host_key=l.host_key AND queued.lane=l.lane
        LEFT JOIN (SELECT host_key,lane,count(*)::int AS items FROM scfd.work_item WHERE state='running' GROUP BY host_key,lane) running
          ON running.host_key=l.host_key AND running.lane=l.lane
        WHERE EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.host_key=l.host_key AND w.lane=l.lane)
        ORDER BY l.host_key,l.lane
        """;

    /// <summary>Reads each host lane's pause and failures with the work queued and running on it.</summary>
    internal static async Task<List<HostHealthModel>> ReadLanesAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null, LanesSql);
        var hosts = new List<HostHealthModel>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            hosts.Add(new HostHealthModel
            {
                HostKey = reader.GetString(0), Lane = reader.GetString(1),
                PausedUntilUtc = reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                ConsecutiveFailures = reader.GetInt32(3), LastChallengeType = reader.IsDBNull(4) ? null : Enum.Parse<ChallengeType>(reader.GetString(4)),
                Queued = reader.GetInt32(5), Running = reader.GetInt32(6),
            });

        return hosts;
    }

    /// <summary>Sets the minimum delay between reads of a host, shared by every source and container on it.</summary>
    internal static async Task SetMinDelayAsync(NpgsqlConnection connection, string hostKey, int minDelayMs, DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(null,
            """
            INSERT INTO scfd.host_state(host_key,min_delay_ms,next_allowed_at,updated_at) VALUES(@host,@delay,@now,@now)
            ON CONFLICT(host_key) DO UPDATE SET min_delay_ms=EXCLUDED.min_delay_ms,updated_at=EXCLUDED.updated_at
            """, ct, ("host", hostKey), ("delay", minDelayMs), ("now", now));
}
