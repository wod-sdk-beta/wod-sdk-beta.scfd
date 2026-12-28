using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Lifts a host's pause as the operator, under the host's fetch lock and the scheduler lock.</summary>
internal sealed partial class HostUnpauser(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IUtcClock clock,
    ILogger<HostUnpauser> logger)
{
    /// <summary>Lifts a host's pause as the operator: the one write that undoes a refusal's lane backoff.</summary>
    /// <remarks>Check <see cref="HostUnpause.WasPaused"/>: an unpaused host still has stale values cleared.</remarks>
    /// <param name="hostKey">The host, as <c>pipelines hosts</c> prints it.</param>
    /// <param name="lane">The one lane to clear, or null for every lane of the host.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <returns>The values before the write, or NotFound for a host with no planned work or a lane it lacks.</returns>
    public async Task<Result<HostUnpause>> UnpauseHostAsync(string hostKey, string? lane = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostKey);

        DateTimeOffset now = clock.UtcNow;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        // The host's fetch lock first, so waiting on a fetch in flight holds no scheduler lock; the scheduler's second.
        await connection.LockFetchHostAsync(transaction, hostKey, ct);
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, ct);

        (DateTimeOffset? PausedUntil, DateTimeOffset? RetryAfterUntil, string? Reason)? host = null;
        await using (NpgsqlCommand read = connection.Command(transaction,
            "SELECT paused_until,retry_after_until,pause_reason FROM scfd.host_state WHERE host_key=@host FOR NO KEY UPDATE", ("host", hostKey)))
        await using (NpgsqlDataReader reader = await read.ExecuteReaderAsync(ct))
        {
            if (await reader.ReadAsync(ct))
                host = (reader.IsDBNull(0) ? null : reader.GetFieldValue<DateTimeOffset>(0),
                    reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1), reader.IsDBNull(2) ? null : reader.GetString(2));
        }

        var lanes = new List<HostLaneUnpause>();
        await using (NpgsqlCommand read = connection.Command(transaction,
            """
            SELECT lane,paused_until,consecutive_failures,last_challenge_type FROM scfd.host_lane
            WHERE host_key=@host AND (@lane::text IS NULL OR lane=@lane) ORDER BY lane FOR NO KEY UPDATE
            """, ("host", hostKey), ("lane", lane)))
        await using (NpgsqlDataReader reader = await read.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
                lanes.Add(new(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1), reader.GetInt32(2),
                    reader.IsDBNull(3) ? null : reader.GetString(3)));
        }

        if (host is null && lanes.Count == 0 && (lane is null || !await HasLanesAsync(connection, transaction, hostKey, ct)))
            return Result<HostUnpause>.Fail(AppErrorFactory.NotFound($"No host '{hostKey}': the engine has planned no work for it."));
        if (lane is not null && lanes.Count == 0)
            return Result<HostUnpause>.Fail(AppErrorFactory.NotFound($"Host '{hostKey}' has no lane '{lane}'."));

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.host_lane SET paused_until=NULL,consecutive_failures=0,updated_at=@now
            WHERE host_key=@host AND (@lane::text IS NULL OR lane=@lane) AND (paused_until IS NOT NULL OR consecutive_failures<>0);
            UPDATE scfd.host_state SET paused_until=NULL,retry_after_until=NULL,pause_reason=NULL,pause_challenge_type=NULL,updated_at=@now
            WHERE host_key=@host AND (paused_until IS NOT NULL OR retry_after_until IS NOT NULL OR pause_reason IS NOT NULL)
            """, ct, ("host", hostKey), ("lane", lane), ("now", now));
        await transaction.CommitAsync(ct);
        string laneKey = lane ?? "*";
        LogHostPauseLifted(hostKey, laneKey);

        return Result<HostUnpause>.Ok(new HostUnpause(hostKey, lane, now, lanes, host?.PausedUntil, host?.RetryAfterUntil, host?.Reason));
    }

    private static async Task<bool> HasLanesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, string hostKey,
        CancellationToken ct)
    {
        await using NpgsqlCommand command = connection.Command(transaction,
            "SELECT EXISTS(SELECT 1 FROM scfd.host_lane WHERE host_key=@host)", ("host", hostKey));

        return await command.ExecuteScalarAsync(ct) is true;
    }

    [LoggerMessage(EventId = 1019, Level = LogLevel.Warning, Message = "The operator lifted host {HostKey}'s pause on lanes {LaneKey}")]
    private partial void LogHostPauseLifted(string hostKey, string laneKey);
}
