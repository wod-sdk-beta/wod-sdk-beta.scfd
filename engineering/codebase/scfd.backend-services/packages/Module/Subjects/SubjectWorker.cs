using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Jobs.Core;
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

    private DateOnly? _rolledOn;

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

        var loop = new DrainLoop(clock, (delay, token) => Task.Delay(delay, timeProvider, token))
        {
            IdleDelay = () => options.CurrentValue.PollInterval,
            FailureDelay = () => options.CurrentValue.PollInterval,
            OnFailed = (exceptionType, failureCount, delay) => LogTickFailed(exceptionType, failureCount, (long)delay.TotalMilliseconds),
            OnRecovered = recovery => LogTickRecovered(recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds),
        };
        await loop.RunAsync(TickAsync, stoppingToken);
    }

    private async Task<bool> TickAsync(CancellationToken stoppingToken)
    {
        await RollPredictionsWhenDueAsync(stoppingToken);
        await using var scope = scopes.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<ISubjectBroker>().ProcessDueAsync(stoppingToken) > 0;
    }

    /// <summary>Re-checks the predicted runs on the first tick of each day; a failed roll waits for the next day.</summary>
    private async Task RollPredictionsWhenDueAsync(CancellationToken stoppingToken)
    {
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        if (_rolledOn == today)
            return;

        _rolledOn = today;

        try
        {
            await using var scope = scopes.CreateAsyncScope();
            int moved = await SubjectBroker.RollPredictionsAsync(
                scope.ServiceProvider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey),
                options.CurrentValue, clock.UtcNow, stoppingToken);
            if (moved > 0)
                LogPredictionsRolled(moved, today);
        }
        catch (Exception error) when (error is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            LogPredictionRollFailed(ExceptionNames.NameOf(error));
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
    private partial void LogTickFailed(
        string exceptionType,
        int failureCount,
        long delayMs);

    [LoggerMessage(EventId = 1604, Level = LogLevel.Information,
        Message = "Subject resolution tick recovered after {FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogTickRecovered(
        int failureCount,
        int suppressedCount,
        long elapsedMs);
}
