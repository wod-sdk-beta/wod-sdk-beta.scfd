using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Jobs.Core;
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

        var loop = new DrainLoop(clock, (delay, token) => Task.Delay(delay, timeProvider, token))
        {
            IdleDelay = () => options.Value.PollInterval,
            FailureDelay = () => options.Value.PollInterval,
            OnFailed = (exceptionType, failureCount, delay) => LogTickFailed(exceptionType, failureCount, (long)delay.TotalMilliseconds),
            OnRecovered = recovery => LogTickRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds),
        };
        await loop.RunAsync(TickAsync, stoppingToken);
    }

    private async Task<bool> TickAsync(CancellationToken stoppingToken)
    {
        await using var scope = scopes.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IPostExtractionBroker>().ProcessDueAsync(stoppingToken) > 0;
    }

    [LoggerMessage(EventId = 1401, Level = LogLevel.Error, Message = "Post extraction tick failed ({ExceptionType}), "
        + "{FailureCount} so far; claimed posts retry after their lease, the next tick in {DelayMs}ms")]
    private partial void LogTickFailed(
        string exceptionType,
        int failureCount,
        long delayMs);

    [LoggerMessage(EventId = 1402, Level = LogLevel.Information,
        Message = "Post extraction tick recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogTickRecovered(
        int failureCount,
        int suppressedCount,
        long elapsedMs);
}
