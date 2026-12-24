using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Drains the post-tags queue while tagging is on and the host's engine worker is enabled.</summary>
internal sealed partial class PostTagsWorker(
    IServiceScopeFactory scopes,
    PostTagsGate gate,
    IOptions<PostTagsOptions> options,
    IOptions<ScfdEngineOptions> engine,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<PostTagsWorker> logger) : BackgroundService
{
    private const string EnabledSettingKey = $"{PostTagsConstants.SectionName}:{nameof(PostTagsOptions.Enabled)}";

    private readonly FailureStreak _tickFailures = new(clock);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!engine.Value.Enabled)
        {
            logger.WorkerSwitchedOff(nameof(PostTagsWorker), WorkerLogExtensions.EngineSettingKey);
            return;
        }

        if (!options.Value.Enabled)
        {
            logger.WorkerSwitchedOff(nameof(PostTagsWorker), EnabledSettingKey);
            return;
        }

        if (!gate.IsEnabled)
        {
            logger.WorkerDependencyMissed(nameof(PostTagsWorker), nameof(IAiRunner));
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            int claimed = 0;

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                claimed = await scope.ServiceProvider.GetRequiredService<IPostTagsBroker>().ProcessDueAsync(stoppingToken);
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

    [LoggerMessage(EventId = 1403, Level = LogLevel.Error, Message = "Post tagging tick failed ({ExceptionType}), "
        + "{FailureCount} so far; claimed posts retry after their lease, the next tick in {DelayMs}ms")]
    private partial void LogTickFailed(string exceptionType, int failureCount, long delayMs);

    [LoggerMessage(EventId = 1404, Level = LogLevel.Information,
        Message = "Post tagging tick recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogTickRecovered(int failureCount, int suppressedCount, long elapsedMs);
}
