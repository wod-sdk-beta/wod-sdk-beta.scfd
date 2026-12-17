using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;

namespace ScfdAdapters.Tests.Integration;

/// <summary>Boots a test host's store as a deployed host does: migrate, then sync the loaded content packages.</summary>
internal static class HostStartup
{
    /// <summary>Migrates the store and syncs the host's content packages, which makes their sources eligible.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="appliedBy">The stamp on applied history rows.</param>
    /// <returns>The committed sync's summary.</returns>
    /// <exception cref="InvalidOperationException">The sync failed before it committed.</exception>
    internal static async Task<ContentPackageSyncSummary> MigrateAndSyncAsync(this IServiceProvider services, string appliedBy)
    {
        await services.MigrateScfdOnStartupAsync(appliedBy);

        return await services.SyncScfdContentPackagesAsync(CancellationToken.None) switch
        {
            Result<ContentPackageSyncSummary>.Success success => success.Value,
            Result<ContentPackageSyncSummary>.Failure failure => throw new InvalidOperationException($"The content package sync failed: {failure.Error.Message}"),
            _ => throw new InvalidOperationException("Unexpected sync result."),
        };
    }
}
