using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Runs each pipeline that states an <see cref="SourceCollectionPipelineOptions.Interval"/>, once at start and then
/// every interval; with none stated it ends at once and runs nothing.</summary>
internal sealed partial class SourceCollectionPipelineService(
    ISourceCollectionPipelines pipelines,
    IOptionsMonitor<SourceCollectionPipelineOptions> options,
    TimeProvider clock,
    ILogger<SourceCollectionPipelineService>? logger = null) : BackgroundService
{
    private readonly ILogger log = logger ?? NullLogger<SourceCollectionPipelineService>.Instance;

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

    private async Task RunEveryAsync(string name, TimeSpan interval, CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval, clock);
        do
        {
            try
            {
                if (await pipelines.RunAsync(name, stoppingToken) is Result<SourceCollectionPipelineRun>.Failure failure)
                    LogRunFailed(name, failure.Error.Type.ToString(), failure.Error.Message);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogRunCrashed(error, name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Source collection pipeline {Pipeline} failed: {Type} {Reason}")]
    private partial void LogRunFailed(string pipeline, string type, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Source collection pipeline {Pipeline} crashed")]
    private partial void LogRunCrashed(Exception error, string pipeline);
}
