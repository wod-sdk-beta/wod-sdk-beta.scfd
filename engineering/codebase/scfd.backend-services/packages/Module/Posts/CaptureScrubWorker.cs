using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Scrubs expired capture bodies when the host starts and then hourly, while the host's engine worker is enabled.</summary>
internal sealed class CaptureScrubWorker(
    IServiceScopeFactory scopes,
    IOptions<ScfdEngineOptions> engine,
    TimeProvider clock,
    ILogger<CaptureScrubWorker> logger) : BackgroundService
{
    private const int Batch = 500;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!engine.Value.Enabled)
            return;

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

            await Task.Delay(Interval, clock, stoppingToken);
        }
    }
}
