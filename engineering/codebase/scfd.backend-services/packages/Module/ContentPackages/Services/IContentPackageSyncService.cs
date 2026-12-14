using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

/// <summary>Defines the sync of every registered content package into the store.</summary>
internal interface IContentPackageSyncService
{
    /// <summary>Syncs the declared publishers, then sources, then categories, in one transaction.</summary>
    /// <param name="cancellationToken">The token that cancels the sync.</param>
    /// <returns>The summary, or the failure that rolled the sync back.</returns>
    Task<Result<ContentPackageSyncSummary>> SyncAsync(CancellationToken cancellationToken = default);
}
