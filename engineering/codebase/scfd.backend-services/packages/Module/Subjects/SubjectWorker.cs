using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Drains the resolution queue and re-checks predicted runs daily, while the layer is enabled.</summary>
internal sealed partial class SubjectWorker(
    IServiceScopeFactory scopes,
    IOptionsMonitor<SubjectOptions> options,
    IOptions<ScfdEngineOptions> engine,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<SubjectWorker> logger) : BackgroundService
{
    private const string EnabledSettingKey = $"{SubjectConstants.SectionName}:{nameof(SubjectOptions.Enabled)}";

    private readonly FailureStreak _tickFailures = new(clock);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!engine.Value.Enabled)
        {
            logger.WorkerSwitchedOff(nameof(SubjectWorker), WorkerLogExtensions.EngineSettingKey);
            return;
        }

        if (!options.CurrentValue.Enabled)
        {
            logger.WorkerSwitchedOff(nameof(SubjectWorker), EnabledSettingKey);
            return;
        }

        DateOnly? rolled = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
            if (rolled != today)
            {
                rolled = today;
                try
                {
                    await using var rollScope = scopes.CreateAsyncScope();
                    int moved = await SubjectBroker.RollPredictionsAsync(
                        rollScope.ServiceProvider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey),
                        options.CurrentValue, clock.UtcNow, stoppingToken);
                    if (moved > 0)
                        LogPredictionsRolled(moved, today);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error)
                {
                    LogPredictionRollFailed(ExceptionNames.NameOf(error));
                }
            }

            int claimed = 0;

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                claimed = await scope.ServiceProvider.GetRequiredService<ISubjectBroker>().ProcessDueAsync(stoppingToken);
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
                    long delayMs = (long)options.CurrentValue.PollInterval.TotalMilliseconds;
                    LogTickFailed(exceptionType, _tickFailures.FailureCount, delayMs);
                }
            }

            if (claimed == 0)
                await Task.Delay(options.CurrentValue.PollInterval, timeProvider, stoppingToken);
        }
    }

    [LoggerMessage(EventId = 1601, Level = LogLevel.Information,
        Message = "Predicted runs of {EventCount} events moved or withdrawn for {Today}")]
    private partial void LogPredictionsRolled(int eventCount, DateOnly today);

    [LoggerMessage(EventId = 1602, Level = LogLevel.Error,
        Message = "Predicted event run roll failed ({ExceptionType}); the worker tries again tomorrow")]
    private partial void LogPredictionRollFailed(string exceptionType);

    [LoggerMessage(EventId = 1603, Level = LogLevel.Error, Message = "Subject resolution tick failed ({ExceptionType}), "
        + "{FailureCount} so far; claimed posts retry after their lease, the next tick in {DelayMs}ms")]
    private partial void LogTickFailed(string exceptionType, int failureCount, long delayMs);

    [LoggerMessage(EventId = 1604, Level = LogLevel.Information,
        Message = "Subject resolution tick recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogTickRecovered(int failureCount, int suppressedCount, long elapsedMs);
}
