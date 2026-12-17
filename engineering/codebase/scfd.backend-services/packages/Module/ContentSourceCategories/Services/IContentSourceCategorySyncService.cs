using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;

/// <summary>Defines the sync of each bound source's external category members into the store.</summary>
internal interface IContentSourceCategorySyncService
{
    /// <summary>Proposes a row for every routed member of every bound enum; reads and writes nothing.</summary>
    /// <param name="bindings">The declared bindings, one per source and enum.</param>
    /// <param name="sources">The accepted sources by key, each holding its stored id.</param>
    /// <returns>The plan; a binding whose source is not accepted is a failure.</returns>
    Result<ContentSourceCategorySyncPlan> Plan(
        IReadOnlyList<ContentSourceCategoryBinding> bindings,
        IReadOnlyDictionary<ContentSourceKey, ContentSourceEntity> sources);

    /// <summary>Upserts a plan's categories in one atomic range; an empty plan makes no call.</summary>
    /// <param name="plan">The plan to write.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>The counts, or the failure of the range.</returns>
    Task<Result<ContentSourceCategorySyncOutcome>> ApplyAsync(ContentSourceCategorySyncPlan plan, CancellationToken cancellationToken = default);
}
