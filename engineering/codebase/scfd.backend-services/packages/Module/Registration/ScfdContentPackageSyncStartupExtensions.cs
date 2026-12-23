using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Syncs the registered content packages into the store before the catalog reconcile.</summary>
public static class ScfdContentPackageSyncStartupExtensions
{
    /// <summary>Runs the content package sync and logs its one outcome; a thrown exception is rethrown.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="ct">The token that cancels the sync.</param>
    /// <returns>The committed sync's summary, or the failure that stopped it before any commit.</returns>
    public static async Task<Result<ContentPackageSyncSummary>> SyncScfdContentPackagesAsync(this IServiceProvider services, CancellationToken ct)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ScfdContentPackageSyncStartupExtensions));
        var clock = scope.ServiceProvider.GetRequiredService<IUtcClock>();
        var started = clock.GetTimestamp();
        Result<ContentPackageSyncSummary> result;
        try
        {
            result = await scope.ServiceProvider.GetRequiredService<IContentPackageSyncService>().SyncAsync(ct);
        }
        // A cancelled start is no failure, and a commit of unknown outcome already has its event.
        catch (Exception exception) when ((exception is not OperationCanceledException || !ct.IsCancellationRequested)
            && !exception.Data.Contains(ContentPackageSyncLogExtensions.ReportedKey))
        {
            logger.SyncThrew(exception.GetType().Name);
            throw;
        }

        if (result is Result<ContentPackageSyncSummary>.Failure { Error: var error })
        {
            // A cause made from an exception names its type; the one failure event carries that name and no more.
            using var exceptionScope = error is ContentPackageSyncError { Cause.Metadata: { } metadata }
                && metadata.TryGetValue(ContentPublisherSyncService.ExceptionTypeKey, out var exceptionType) && exceptionType is not null
                    ? logger.BeginScope(new Dictionary<string, object> { ["ExceptionType"] = exceptionType })
                    : null;
            logger.SyncFailed(error);
            return result;
        }

        var summary = ((Result<ContentPackageSyncSummary>.Success)result).Value;
        long elapsedMs = (long)clock.GetElapsedTime(started).TotalMilliseconds;
        logger.Synced(summary.ContentPublishersAdded, summary.ContentPublishersUpdated,
            summary.ContentSourcesAdded, summary.ContentSourcesUpdated,
            summary.CategoriesAdded, summary.CategoriesUpdated, summary.PipelineTargetsAdded, summary.PipelineTargetsUpdated,
            elapsedMs);
        if (summary.UndeclaredPipelineTargets is { Count: > 0 } undeclared)
            logger.PipelineTargetsUndeclared(undeclared.Count, string.Join(", ", undeclared));
        return result;
    }
}
