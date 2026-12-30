using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Scrubs expired capture bodies hourly and readies capture partitions daily while the engine is on.</summary>
internal sealed partial class CaptureScrubWorker(
    IServiceScopeFactory scopes,
    IOptions<ScfdEngineOptions> engine,
    CapturePartitions partitions,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<CaptureScrubWorker> logger) : BackgroundService
{
    private const int Batch = 500;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan PartitionInterval = TimeSpan.FromDays(1);

    private readonly FailureStreak _scrubFailures = new(clock);
    private readonly FailureStreak _partitionFailures = new(clock);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!engine.Value.Enabled)
        {
            logger.WorkerSwitchedOff(nameof(CaptureScrubWorker), WorkerLogExtensions.EngineSettingKey);
            return;
        }

        var partitionsDue = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dataSource = scope.ServiceProvider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
                int scrubbed = 0, batch;

                do
                {
                    batch = await PostgresLinkRepository.ScrubExpiredCaptureRangeAsync(dataSource, clock.UtcNow, Batch, stoppingToken);
                    scrubbed += batch;
                }
                while (batch == Batch);

                if (scrubbed > 0)
                    LogCapturesScrubbed(scrubbed);
                if (_scrubFailures.End() is { } recovery)
                    LogScrubRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                string exceptionType = ExceptionNames.NameOf(error);
                if (_scrubFailures.ShouldWrite(exceptionType))
                {
                    long delayMs = (long)Interval.TotalMilliseconds;
                    LogScrubFailed(exceptionType, _scrubFailures.FailureCount, delayMs);
                }
            }

            if (clock.UtcNow >= partitionsDue && await TryEnsurePartitionsAsync(stoppingToken))
                partitionsDue = clock.UtcNow + PartitionInterval;

            await Task.Delay(Interval, timeProvider, stoppingToken);
        }
    }

    /// <summary>Creates the missing capture partitions; false when that failed and is due again.</summary>
    private async Task<bool> TryEnsurePartitionsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await partitions.EnsureAsync(stoppingToken);
            if (_partitionFailures.End() is { } recovery)
                LogPartitionsRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds);

            return true;
        }
        catch (Exception error) when (!stoppingToken.IsCancellationRequested)
        {
            string exceptionType = ExceptionNames.NameOf(error);
            if (_partitionFailures.ShouldWrite(exceptionType))
            {
                long delayMs = (long)Interval.TotalMilliseconds;
                LogPartitionsFailed(exceptionType, _partitionFailures.FailureCount, delayMs);
            }

            return false;
        }
    }

    [LoggerMessage(EventId = 1301, Level = LogLevel.Information, Message = "Bodies of {CaptureCount} expired captures scrubbed")]
    private partial void LogCapturesScrubbed(int captureCount);

    [LoggerMessage(EventId = 1302, Level = LogLevel.Error,
        Message = "Expired capture scrub failed ({ExceptionType}), {FailureCount} so far; retrying in {DelayMs}ms")]
    private partial void LogScrubFailed(
        string exceptionType,
        int failureCount,
        long delayMs);

    [LoggerMessage(EventId = 1303, Level = LogLevel.Information,
        Message = "Expired capture scrub recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogScrubRecovered(
        int failureCount,
        int suppressedCount,
        long elapsedMs);

    [LoggerMessage(EventId = 1304, Level = LogLevel.Error,
        Message = "Capture partition creation failed ({ExceptionType}), {FailureCount} so far; retrying in {DelayMs}ms")]
    private partial void LogPartitionsFailed(
        string exceptionType,
        int failureCount,
        long delayMs);

    [LoggerMessage(EventId = 1305, Level = LogLevel.Information,
        Message = "Capture partition creation recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogPartitionsRecovered(
        int failureCount,
        int suppressedCount,
        long elapsedMs);
}
