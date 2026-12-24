using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Drains the extraction queue while the host composes AI and demand and its engine worker runs.</summary>
internal sealed partial class PostExtractionWorker(
    IServiceScopeFactory scopes,
    IOptions<PostExtractionOptions> options,
    IOptions<ScfdEngineOptions> engine,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<PostExtractionWorker> logger) : BackgroundService
{
    private readonly FailureStreak _tickFailures = new(clock);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!engine.Value.Enabled)
        {
            logger.WorkerSwitchedOff(nameof(PostExtractionWorker), WorkerLogExtensions.EngineSettingKey);
            return;
        }

        await using (var probe = scopes.CreateAsyncScope())
            if (probe.ServiceProvider.GetRequiredService<PostExtractionGate>().MissingDependencyType is { } dependencyType)
            {
                logger.WorkerDependencyMissed(nameof(PostExtractionWorker), dependencyType);
                return;
            }
        while (!stoppingToken.IsCancellationRequested)
        {
            int claimed = 0;

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                claimed = await scope.ServiceProvider.GetRequiredService<IPostExtractionBroker>().ProcessDueAsync(stoppingToken);
                if (_tickFailures.End() is { } recovery)
                    LogTickRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                string exceptionType = ExceptionNames.NameOf(error);
                if (_tickFailures.ShouldWrite(exceptionType))
                {
                    long delayMs = (long)options.Value.PollInterval.TotalMilliseconds;
                    LogTickFailed(exceptionType, _tickFailures.FailureCount, delayMs);
                }
            }

            if (claimed == 0)
                await Task.Delay(options.Value.PollInterval, timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(EventId = 1401, Level = LogLevel.Error, Message = "Post extraction tick failed ({ExceptionType}), "
        + "{FailureCount} so far; claimed posts retry after their lease, the next tick in {DelayMs}ms")]
    private partial void LogTickFailed(string exceptionType, int failureCount, long delayMs);

    [LoggerMessage(EventId = 1402, Level = LogLevel.Information,
        Message = "Post extraction tick recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogTickRecovered(int failureCount, int suppressedCount, long elapsedMs);
}
