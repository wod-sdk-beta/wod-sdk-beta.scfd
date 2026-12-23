using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Scrubs expired capture bodies hourly and readies capture partitions daily while the engine is on.</summary>
internal sealed class CaptureScrubWorker(
    IServiceScopeFactory scopes,
    IOptions<ScfdEngineOptions> engine,
    CapturePartitions partitions,
    TimeProvider clock,
    ILogger<CaptureScrubWorker> logger) : BackgroundService
{
    private const int Batch = 500;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeSpan PartitionInterval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!engine.Value.Enabled)
            return;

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
                    batch = await CaptureScrub.RunAsync(dataSource, clock.GetUtcNow(), Batch, stoppingToken);
                    scrubbed += batch;
                }
                while (batch == Batch);

                if (scrubbed > 0)
                    logger.LogInformation("Scrubbed the bodies of {Count} expired captures", scrubbed);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Scrubbing expired captures failed; the worker tries again at the next interval");
            }

            if (clock.GetUtcNow() >= partitionsDue && await TryEnsurePartitionsAsync(stoppingToken))
                partitionsDue = clock.GetUtcNow() + PartitionInterval;

            await Task.Delay(Interval, clock, stoppingToken);
        }
    }

    /// <summary>Creates the missing capture partitions; false when that failed and is due again.</summary>
    private async Task<bool> TryEnsurePartitionsAsync(CancellationToken stoppingToken)
    {
        try
        {
            await partitions.EnsureAsync(stoppingToken);

            return true;
        }
        catch (Exception error) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogError(error, "Creating the capture partitions failed; the worker tries again at the next interval");

            return false;
        }
    }
}
