using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Accesses host lanes, with their host's pause and pace.</summary>
internal static class PostgresHostRepository
{
    /// <summary>Holds the read of the host lanes; a count reads one open state, never the finished work.</summary>
    internal const string LanesSql = """
        SELECT l.host_key,l.lane,l.paused_until,l.consecutive_failures,l.last_challenge_type,
          COALESCE(queued.items,0),COALESCE(running.items,0),
          GREATEST(h.paused_until,h.retry_after_until),h.pause_reason,h.pause_challenge_type
        FROM scfd.host_lane l
        LEFT JOIN scfd.host_state h ON h.host_key=l.host_key
        LEFT JOIN (SELECT host_key,lane,count(*)::int AS items FROM scfd.work_item WHERE state='queued' GROUP BY host_key,lane) queued
          ON queued.host_key=l.host_key AND queued.lane=l.lane
        LEFT JOIN (SELECT host_key,lane,count(*)::int AS items FROM scfd.work_item WHERE state='running' GROUP BY host_key,lane) running
          ON running.host_key=l.host_key AND running.lane=l.lane
        WHERE EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.host_key=l.host_key AND w.lane=l.lane)
        ORDER BY l.host_key,l.lane
        """;

    /// <summary>Tells per host lane whether a claimable item belongs to a run kind the host's pause holds.</summary>
    private const string HeldLanesSql = """
        SELECT w.host_key,w.lane,bool_or(r.type<>'post_content_processing')
        FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id
        WHERE w.host_key = ANY(@hosts)
          AND (w.state='queued' OR (w.state='running' AND w.lease_until<=@now))
        GROUP BY w.host_key,w.lane
        """;

    /// <summary>Reads each host lane's pause in force and failures with the work queued and running on it.</summary>
    internal static async Task<List<HostHealthModel>> ReadLanesAsync(
        NpgsqlConnection connection,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var rows = new List<(HostHealthModel Health, DateTimeOffset? LaneUntil, DateTimeOffset? HostUntil, string? Reason, string? Challenge)>();
        await using (NpgsqlCommand command = connection.Command(null, LanesSql))
        await using (NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                rows.Add((new HostHealthModel
                    {
                        HostKey = reader.GetString(0), Lane = reader.GetString(1), ConsecutiveFailures = reader.GetInt32(3),
                        LastChallengeType = reader.IsDBNull(4) ? null : Enum.Parse<ChallengeType>(reader.GetString(4)),
                        Queued = reader.GetInt32(5), Running = reader.GetInt32(6),
                    },
                    reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                    reader.IsDBNull(7) ? null : reader.GetFieldValue<DateTimeOffset>(7),
                    reader.IsDBNull(8) ? null : reader.GetString(8), reader.IsDBNull(9) ? null : reader.GetString(9)));
        }

        string[] paused = [.. rows.Where(row => row.HostUntil > now).Select(row => row.Health.HostKey).Distinct(StringComparer.Ordinal)];
        var held = paused.Length > 0 ? await ReadHeldLanesAsync(connection, null, paused, now, ct) : [];

        return [.. rows.Select(row =>
        {
            // A lane the read found no item for is held, as the claim holds any kind but Post Content Processing.
            bool isHeld = held.GetValueOrDefault((row.Health.HostKey, row.Health.Lane), true);
            var (until, reason, scope) = ContentSourceOverviewRules.Pause(isHeld ? row.HostUntil : null, isHeld ? row.Reason : null,
                row.LaneUntil, row.Health.LastChallengeType?.ToString(), now);

            return row.Health with
            {
                PausedUntilUtc = until, PauseReasonType = reason, PauseScopeType = scope,
                PauseChallengeType = scope switch
                {
                    // The host's kind goes with its reason: a row whose reason was cleared keeps no kind of this pause.
                    HostPauseScopeType.Host => row.Reason is null ? null : SnakeCaseEnum<ChallengeType>.ReadStored(row.Challenge),
                    HostPauseScopeType.Lane => row.Health.LastChallengeType,
                    _ => null,
                },
            };
        })];
    }

    /// <summary>Reads which lanes of the given hosts hold claimable work, and whether the host's pause holds it.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The read's snapshot, or null.</param>
    /// <param name="hostKeys">The hosts to read.</param>
    /// <param name="now">The time a running item's lease is judged against.</param>
    /// <param name="ct">The token that cancels the read.</param>
    internal static async Task<Dictionary<(string Host, string Lane), bool>> ReadHeldLanesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string[] hostKeys,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var held = new Dictionary<(string Host, string Lane), bool>();
        await using NpgsqlCommand command = connection.Command(transaction, HeldLanesSql, ("hosts", hostKeys), ("now", now));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            held[(reader.GetString(0), reader.GetString(1))] = reader.GetBoolean(2);

        return held;
    }

    /// <summary>Sets the minimum delay between reads of a host, shared by every source on it.</summary>
    internal static async Task SetMinDelayAsync(
        NpgsqlConnection connection,
        string hostKey,
        int minDelayMs,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(null,
            """
            INSERT INTO scfd.host_state(host_key,min_delay_ms,next_allowed_at,updated_at) VALUES(@host,@delay,@now,@now)
            ON CONFLICT(host_key) DO UPDATE SET min_delay_ms=EXCLUDED.min_delay_ms,updated_at=EXCLUDED.updated_at
            """, ct, ("host", hostKey), ("delay", minDelayMs), ("now", now));
    }

    /// <summary>Reads until when the host and lane hold a rate-limited item; null past its resume limit.</summary>
    /// <remarks>A gated item asked for nothing, so the limit does not hold it.</remarks>
    internal static async Task<DateTimeOffset?> ReadResumeAtAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string hostKey,
        string lane,
        Guid itemId,
        DateTimeOffset? retryAt,
        int limit,
        bool isGated,
        CancellationToken ct)
    {
        await using var command = connection.Command(transaction, """
            SELECT GREATEST(h.paused_until,h.retry_after_until,l.paused_until,@retry::timestamptz)
            FROM scfd.host_state h JOIN scfd.host_lane l ON l.host_key=h.host_key
            WHERE h.host_key=@host AND l.lane=@lane AND (@gated OR (
              SELECT count(*) FROM scfd.step_attempts
              WHERE work_item_id=@item AND outcome='rate_limited' AND http_status IS NOT NULL) < @limit)
            """, ("host", hostKey), ("lane", lane), ("item", itemId),
            ("retry", retryAt), ("limit", limit), ("gated", isGated));
        await using var reader = await command.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct) || reader.IsDBNull(0))
            return null;

        return reader.GetFieldValue<DateTimeOffset>(0);
    }

    /// <summary>Locks a lane's row and reads its refusals in a row; zero without the row.</summary>
    internal static async Task<int> LockLaneFailuresAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string hostKey,
        string lane,
        CancellationToken ct)
    {
        return await connection.ScalarAsync(transaction,
            "SELECT consecutive_failures FROM scfd.host_lane WHERE host_key=@host AND lane=@lane FOR NO KEY UPDATE", ct,
            ("host", hostKey), ("lane", lane)) is int failures ? failures : 0;
    }

    /// <summary>Pauses a lane, never shortening its pause, and stores its failures and last challenge.</summary>
    /// <remarks>A replay keeps the stored challenge when it names none.</remarks>
    internal static async Task PauseLaneAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string hostKey,
        string lane,
        int failures,
        bool isReplay,
        ChallengeType? challenge,
        TimeSpan pause,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET consecutive_failures=@failures,
              last_challenge_type=CASE WHEN @replay THEN COALESCE(@challenge,last_challenge_type) ELSE @challenge END,
              paused_until=greatest(coalesce(paused_until,@now),@now+@pause),updated_at=@now
            WHERE host_key=@host AND lane=@lane
            """, ct, ("host", hostKey), ("lane", lane), ("now", now), ("pause", pause),
            ("failures", failures), ("replay", isReplay), ("challenge", challenge?.ToString()));
    }

    /// <summary>Ends an open lane's refusal streak once a network step on it succeeds; a read detail marks recovery.</summary>
    internal static Task<int> ClearBackoffAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string hostKey,
        string lane,
        bool hasReadDetail,
        DateTimeOffset now,
        CancellationToken ct)
    {
        // A refusal or a lifted pause moves updated_at past recovered_at, so only the first detail read after one writes.
        // A page that arrives while the lane is paused was asked for before the refusal, by another run on the lane.
        return connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET consecutive_failures=0,last_challenge_type=NULL,
              recovered_at=CASE WHEN @detail THEN @now ELSE recovered_at END,updated_at=@now
            WHERE host_key=@host AND lane=@lane AND (paused_until IS NULL OR paused_until<=@now)
              AND (consecutive_failures<>0 OR last_challenge_type IS NOT NULL
              OR @detail AND recovered_at IS DISTINCT FROM updated_at)
            """, ct, ("host", hostKey), ("lane", lane), ("now", now), ("detail", hasReadDetail));
    }

    /// <summary>Locks a host's row and reads its pause, Retry-After and reason; null without the row.</summary>
    internal static async Task<(
        DateTimeOffset? PausedUntil,
        DateTimeOffset? RetryAfterUntil,
        string? Reason
    )?> LockPauseAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string hostKey,
        CancellationToken ct)
    {
        await using NpgsqlCommand read = connection.Command(transaction,
            "SELECT paused_until,retry_after_until,pause_reason FROM scfd.host_state WHERE host_key=@host FOR NO KEY UPDATE", ("host", hostKey));
        await using NpgsqlDataReader reader = await read.ExecuteReaderAsync(ct);

        if (!await reader.ReadAsync(ct))
            return null;

        return (reader.IsDBNull(0) ? null : reader.GetFieldValue<DateTimeOffset>(0),
            reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1), reader.IsDBNull(2) ? null : reader.GetString(2));
    }

    /// <summary>Locks a host's lanes, or the one named, and reads their pause state, ordered by lane.</summary>
    internal static async Task<List<HostLaneUnpause>> LockLanesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string hostKey,
        string? lane,
        CancellationToken ct)
    {
        var lanes = new List<HostLaneUnpause>();
        await using NpgsqlCommand read = connection.Command(transaction,
            """
            SELECT lane,paused_until,consecutive_failures,last_challenge_type FROM scfd.host_lane
            WHERE host_key=@host AND (@lane::text IS NULL OR lane=@lane) ORDER BY lane FOR NO KEY UPDATE
            """, ("host", hostKey), ("lane", lane));
        await using NpgsqlDataReader reader = await read.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            lanes.Add(new(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1), reader.GetInt32(2),
                reader.IsDBNull(3) ? null : reader.GetString(3)));

        return lanes;
    }

    /// <summary>Reads whether the host has any lane.</summary>
    internal static async Task<bool> HasLanesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string hostKey,
        CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(transaction,
            "SELECT EXISTS(SELECT 1 FROM scfd.host_lane WHERE host_key=@host)", ("host", hostKey));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    /// <summary>Clears the pause of the host and of its lanes, or of the one lane named.</summary>
    internal static async Task LiftPauseAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string hostKey,
        string? lane,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET paused_until=NULL,consecutive_failures=0,updated_at=@now
            WHERE host_key=@host AND (@lane::text IS NULL OR lane=@lane) AND (paused_until IS NOT NULL OR consecutive_failures<>0);
            UPDATE scfd.host_state SET paused_until=NULL,retry_after_until=NULL,pause_reason=NULL,pause_challenge_type=NULL,updated_at=@now
            WHERE host_key=@host AND (paused_until IS NOT NULL OR retry_after_until IS NOT NULL OR pause_reason IS NOT NULL)
            """, ct, ("host", hostKey), ("lane", lane), ("now", now));
    }
}
