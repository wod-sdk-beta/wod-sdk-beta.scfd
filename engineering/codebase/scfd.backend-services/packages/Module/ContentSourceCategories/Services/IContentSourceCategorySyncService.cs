using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;

/// <summary>Defines the sync of each bound source's external category members into the store.</summary>
internal interface IContentSourceCategorySyncService
{
    /// <summary>Upserts a row for every routed member of every bound enum in one atomic range.</summary>
    /// <param name="bindings">The declared bindings, one per source and enum; none makes no call.</param>
    /// <param name="sources">The accepted sources by key, each holding its stored id.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>The counts, or the failure; a binding whose source is not accepted fails before any write.</returns>
    Task<Result<ContentSourceCategorySyncOutcome>> SyncAsync(
        IReadOnlyList<ContentSourceCategoryBinding> bindings,
        IReadOnlyDictionary<ContentSourceKey, ContentSourceEntity> sources,
        CancellationToken cancellationToken = default);
}
