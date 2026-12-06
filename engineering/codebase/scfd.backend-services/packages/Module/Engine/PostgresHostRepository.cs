using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL over the hosts the engine paces: <c>scfd.host_lane</c> with its queued work and
/// <c>scfd.host_state</c>'s reading pace. The fetch lease over the same rows is <c>PostgresFetchHostRepository</c>.</summary>
internal static class PostgresHostRepository
{
    /// <summary>Reads each host lane's pause and failures with the work queued and running on it.</summary>
    internal static async Task<List<HostHealthModel>> ReadLanesAsync(NpgsqlConnection connection, CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(null,
            """
            SELECT l.host_key,l.lane,l.paused_until,l.consecutive_failures,l.last_challenge_kind,
              count(*) FILTER(WHERE w.state='queued')::int,count(*) FILTER(WHERE w.state='running')::int
            FROM scfd.host_lane l JOIN scfd.work_item w ON w.host_key=l.host_key AND w.lane=l.lane
             GROUP BY l.host_key,l.lane ORDER BY l.host_key,l.lane
            """);
        var hosts = new List<HostHealthModel>();
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            hosts.Add(new HostHealthModel
            {
                HostKey = reader.GetString(0), Lane = reader.GetString(1),
                PausedUntilUtc = reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                ConsecutiveFailures = reader.GetInt32(3), LastChallengeKind = reader.IsDBNull(4) ? null : Enum.Parse<ChallengeKind>(reader.GetString(4)),
                Queued = reader.GetInt32(5), Running = reader.GetInt32(6),
            });

        return hosts;
    }

    /// <summary>Sets the minimum delay between reads of a host; the host's row is shared by every source and container on the
    /// host, and the planner creates it the same way.</summary>
    internal static async Task SetMinDelayAsync(NpgsqlConnection connection, string hostKey, int minDelayMs, DateTimeOffset now,
        CancellationToken ct) =>
        await connection.ExecuteAsync(null,
            """
            INSERT INTO scfd.host_state(host_key,min_delay_ms,next_allowed_at,updated_at) VALUES(@host,@delay,@now,@now)
            ON CONFLICT(host_key) DO UPDATE SET min_delay_ms=EXCLUDED.min_delay_ms,updated_at=EXCLUDED.updated_at
            """, ct, ("host", hostKey), ("delay", minDelayMs), ("now", now));
}
