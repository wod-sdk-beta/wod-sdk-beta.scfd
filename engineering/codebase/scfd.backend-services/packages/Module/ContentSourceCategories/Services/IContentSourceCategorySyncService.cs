using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;

/// <summary>Defines the sync of each bound source's external category members into the store.</summary>
internal interface IContentSourceCategorySyncService
{
    /// <summary>Diffs every bound enum member against the stored rows and writes nothing.</summary>
    /// <param name="cancellationToken">The token that cancels the reads.</param>
    /// <returns>The plan.</returns>
    Task<ContentSourceCategorySyncPlan> PlanAsync(CancellationToken cancellationToken = default);

    /// <summary>Writes a plan's categories.</summary>
    /// <param name="plan">The plan to write.</param>
    /// <param name="cancellationToken">The token that cancels the writes.</param>
    /// <returns>Success, or the first write's failure.</returns>
    Task<Result> ApplyAsync(ContentSourceCategorySyncPlan plan, CancellationToken cancellationToken = default);
}
