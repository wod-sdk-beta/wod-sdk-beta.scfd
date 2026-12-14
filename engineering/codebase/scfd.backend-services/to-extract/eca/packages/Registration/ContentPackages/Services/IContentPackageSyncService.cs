using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Eca.ContentPackages.Services;

/// <summary>Defines the sync of every registered content package into the store.</summary>
public interface IContentPackageSyncService
{
    /// <summary>Syncs the declared publishers, then sources, then categories, in one transaction.</summary>
    /// <param name="cancellationToken">The token that cancels the sync.</param>
    /// <returns>The summary, or the failure that rolled the sync back.</returns>
    Task<Result<ContentPackageSyncSummary>> SyncAsync(CancellationToken cancellationToken = default);
}
