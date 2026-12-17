using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Syncs the registered content packages into the store before the catalog reconcile.</summary>
public static class ScfdContentPackageSyncStartupExtensions
{
    /// <summary>Runs the content package sync and logs its one outcome; a failure is returned, never thrown.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="ct">The token that cancels the sync.</param>
    /// <returns>The committed sync's summary, or the failure that stopped it before any commit.</returns>
    public static async Task<Result<ContentPackageSyncSummary>> SyncScfdContentPackagesAsync(this IServiceProvider services, CancellationToken ct)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ScfdContentPackageSyncStartupExtensions));
        var clock = scope.ServiceProvider.GetService<TimeProvider>() ?? TimeProvider.System;
        var started = clock.GetTimestamp();
        var result = await scope.ServiceProvider.GetRequiredService<IContentPackageSyncService>().SyncAsync(ct);
        if (result is Result<ContentPackageSyncSummary>.Failure { Error: var error })
        {
            logger.SyncFailed(error);
            return result;
        }

        var summary = ((Result<ContentPackageSyncSummary>.Success)result).Value;
        logger.Synced(summary.ContentPublishersAdded, summary.ContentPublishersUpdated, summary.ContentPublishersRestored,
            summary.ContentSourcesAdded, summary.ContentSourcesUpdated, summary.ContentSourcesRestored,
            summary.CategoriesAdded, summary.CategoriesUpdated, (long)clock.GetElapsedTime(started).TotalMilliseconds);
        return result;
    }
}
