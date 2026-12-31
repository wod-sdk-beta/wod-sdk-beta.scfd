using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Runs each pipeline that states an <c>Interval</c>, once at start and then every interval.</summary>
internal sealed partial class SourceCollectionPipelineService(
    ISourceCollectionPipelines pipelines,
    IOptionsMonitor<SourceCollectionPipelineOptions> options,
    IUtcClock clock,
    TimeProvider timeProvider,
    ILogger<SourceCollectionPipelineService>? logger = null) : BackgroundService
{
    private readonly ILogger _logger = logger ?? NullLogger<SourceCollectionPipelineService>.Instance;

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scheduled = pipelines.Names
            .Select(name => (Name: name, options.Get(name).Interval))
            .Where(pipeline => pipeline.Interval > TimeSpan.Zero)
            .ToList();

        return scheduled.Count == 0
            ? Task.CompletedTask
            : Task.WhenAll(scheduled.Select(pipeline => RunEveryAsync(pipeline.Name, pipeline.Interval!.Value, stoppingToken)));
    }

    private async Task RunEveryAsync(
        string name,
        TimeSpan interval,
        CancellationToken stoppingToken)
    {
        var failures = new FailureStreak(clock);
        long delayMs = (long)interval.TotalMilliseconds;
        using var timer = new PeriodicTimer(interval, timeProvider);
        do
        {
            try
            {
                if (await pipelines.RunAsync(name, stoppingToken) is Result<SourceCollectionPipelineRun>.Failure failure)
                {
                    string errorName = failure.Error.Type.ToString();
                    if (failures.ShouldWrite(errorName))
                        LogRunFailed(name, failure.Error.Type, failures.FailureCount, delayMs);
                }
                else if (failures.End() is { } recovery)
                {
                    LogRunRecovered(name, recovery.FailureCount, recovery.SuppressedCount, (long)recovery.Elapsed.TotalMilliseconds);
                }
            }
            catch (Exception error) when (error is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                string exceptionType = ExceptionNames.NameOf(error);
                if (failures.ShouldWrite(exceptionType))
                    LogRunCrashed(name, exceptionType, failures.FailureCount, delayMs);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(EventId = 5001, Level = LogLevel.Warning, Message = "Source collection pipeline {PipelineName} failed ({ErrorType}), "
        + "{FailureCount} so far; the next run is in {DelayMs}ms")]
    private partial void LogRunFailed(
        string pipelineName,
        AppErrorType errorType,
        int failureCount,
        long delayMs);

    [LoggerMessage(EventId = 5002, Level = LogLevel.Error, Message = "Source collection pipeline {PipelineName} crashed ({ExceptionType}), "
        + "{FailureCount} so far; the next run is in {DelayMs}ms")]
    private partial void LogRunCrashed(
        string pipelineName,
        string exceptionType,
        int failureCount,
        long delayMs);

    [LoggerMessage(EventId = 5003, Level = LogLevel.Information, Message = "Source collection pipeline {PipelineName} recovered after "
        + "{FailureCount} failures, {SuppressedCount} not logged, in {ElapsedMs}ms")]
    private partial void LogRunRecovered(
        string pipelineName,
        int failureCount,
        int suppressedCount,
        long elapsedMs);
}
