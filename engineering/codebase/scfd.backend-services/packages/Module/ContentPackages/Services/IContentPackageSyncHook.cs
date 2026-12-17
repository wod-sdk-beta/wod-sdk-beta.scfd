using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

/// <summary>Defines a consumer's steps inside the content package sync's transaction.</summary>
internal interface IContentPackageSyncHook
{
    /// <summary>Runs once the transaction has begun, before the sync reads the store: a lock, for one.</summary>
    /// <param name="cancellationToken">The token that cancels the step.</param>
    /// <returns>A task that completes with the step.</returns>
    Task OnBegunAsync(CancellationToken cancellationToken = default);

    /// <summary>Runs after the sync's writes, before the commit: the consumer's rows for new sources, and its check.</summary>
    /// <param name="summary">What the sync wrote.</param>
    /// <param name="cancellationToken">The token that cancels the step.</param>
    /// <returns>Success, or the failure that rolls the whole sync back.</returns>
    Task<Result> OnAppliedAsync(ContentPackageSyncSummary summary, CancellationToken cancellationToken = default);
}
