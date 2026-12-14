using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Syncs the registered content packages into the store before the catalog reconcile.</summary>
public static partial class ScfdContentPackageSyncStartupExtensions
{
    /// <summary>Runs the content package sync and logs its summary; a conflict or failure is only logged.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="ct">The token that cancels the sync.</param>
    /// <returns>The sync's summary, or its failure.</returns>
    public static async Task<Result<ContentPackageSyncSummary>> SyncScfdContentPackagesAsync(this IServiceProvider services, CancellationToken ct)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(ScfdContentPackageSyncStartupExtensions));
        var result = await scope.ServiceProvider.GetRequiredService<IContentPackageSyncService>().SyncAsync(ct);
        if (result is Result<ContentPackageSyncSummary>.Failure { Error: var error })
        {
            LogSyncFailed(logger, error.Message);
            return result;
        }

        var summary = ((Result<ContentPackageSyncSummary>.Success)result).Value;
        LogSynced(logger, summary.ContentPublishersAdded, summary.ContentPublishersUpdated, summary.ContentPublishersRetired,
            summary.ContentPublishersRestored, summary.ContentSourcesAdded, summary.ContentSourcesUpdated, summary.ContentSourcesRetired,
            summary.ContentSourcesRestored, summary.CategoriesAdded, summary.CategoriesUpdated);
        foreach (var conflict in summary.Conflicts)
            LogConflict(logger, conflict.Key.Value, conflict.Error.Message);
        return result;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Content packages synced: publishers {PublishersAdded} added, {PublishersUpdated} updated, "
        + "{PublishersRetired} retired, {PublishersRestored} restored; sources {SourcesAdded} added, {SourcesUpdated} updated, "
        + "{SourcesRetired} retired, {SourcesRestored} restored; categories {CategoriesAdded} added, {CategoriesUpdated} updated")]
    private static partial void LogSynced(ILogger logger, int publishersAdded, int publishersUpdated, int publishersRetired, int publishersRestored,
        int sourcesAdded, int sourcesUpdated, int sourcesRetired, int sourcesRestored, int categoriesAdded, int categoriesUpdated);

    [LoggerMessage(Level = LogLevel.Error, Message = "Content source {Key} kept its stored row: {Reason}")]
    private static partial void LogConflict(ILogger logger, string key, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "The content package sync rolled back: {Reason}")]
    private static partial void LogSyncFailed(ILogger logger, string reason);
}
