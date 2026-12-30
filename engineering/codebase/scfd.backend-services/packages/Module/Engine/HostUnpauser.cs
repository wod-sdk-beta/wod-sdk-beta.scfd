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
    public async Task<Result<HostUnpause>> UnpauseHostAsync(
        string hostKey,
        string? lane = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostKey);

        DateTimeOffset now = clock.UtcNow;
        await using NpgsqlConnection connection = await database.OpenConnectionAsync(ct);
        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync(ct);
        // The host's fetch lock first, so waiting on a fetch in flight holds no scheduler lock; the scheduler's second.
        await connection.LockFetchHostAsync(transaction, hostKey, ct);
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, ct);

        var host = await PostgresHostRepository.LockPauseAsync(connection, transaction, hostKey, ct);
        List<HostLaneUnpause> lanes = await PostgresHostRepository.LockLanesAsync(connection, transaction, hostKey, lane, ct);

        if (host is null && lanes.Count == 0
            && (lane is null || !await PostgresHostRepository.HasLanesAsync(connection, transaction, hostKey, ct)))
            return Result<HostUnpause>.Fail(EngineErrorTexts.HostUnknown.ToError(AppErrorType.NotFound, [("host", hostKey)]));
        if (lane is not null && lanes.Count == 0)
            return Result<HostUnpause>.Fail(EngineErrorTexts.LaneUnknown.ToError(AppErrorType.NotFound, [("host", hostKey), ("lane", lane)]));

        await PostgresHostRepository.LiftPauseAsync(connection, transaction, hostKey, lane, now, ct);
        await transaction.CommitAsync(ct);
        string laneKey = lane ?? "*";
        LogHostPauseLifted(hostKey, laneKey);

        return Result<HostUnpause>.Ok(new HostUnpause(hostKey, lane, now, lanes, host?.PausedUntil, host?.RetryAfterUntil, host?.Reason));
    }

    [LoggerMessage(EventId = 1019, Level = LogLevel.Warning, Message = "The operator lifted host {HostKey}'s pause on lanes {LaneKey}")]
    private partial void LogHostPauseLifted(string hostKey, string laneKey);
}
