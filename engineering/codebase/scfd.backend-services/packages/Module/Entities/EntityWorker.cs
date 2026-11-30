using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Entities;

/// <summary>Drains the resolution queue and once a UTC day re-checks predicted event runs, while the entity layer and the
/// host's engine worker are enabled.</summary>
internal sealed class EntityWorker(
    IServiceScopeFactory scopes,
    IOptionsMonitor<EntityOptions> options,
    IOptions<ScfdEngineOptions> engine,
    TimeProvider clock,
    ILogger<EntityWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!engine.Value.Enabled || !options.CurrentValue.Enabled)
            return;

        DateOnly? rolled = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
            if (rolled != today)
            {
                rolled = today;
                try
                {
                    await using var rollScope = scopes.CreateAsyncScope();
                    int moved = await EntityBroker.RollPredictionsAsync(
                        rollScope.ServiceProvider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey),
                        options.CurrentValue, clock.GetUtcNow(), stoppingToken);
                    if (moved > 0)
                        logger.LogInformation("Moved or withdrew the predicted run of {Count} events for {Today}", moved, today);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception error)
                {
                    logger.LogError(error, "Rolling predicted event runs failed; the worker tries again tomorrow");
                }
            }

            int claimed = 0;

            try
            {
                await using var scope = scopes.CreateAsyncScope();
                claimed = await scope.ServiceProvider.GetRequiredService<IEntityBroker>().ProcessDueAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Entity resolution tick failed; claimed posts retry after their lease");
            }

            if (claimed == 0)
                await Task.Delay(options.CurrentValue.PollInterval, clock, stoppingToken);
        }
    }
}
