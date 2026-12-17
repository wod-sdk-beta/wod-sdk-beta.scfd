using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;

/// <summary>Accesses content source categories, which are never deleted: a retired member keeps its row.</summary>
internal interface IContentSourceCategoryRepository : IReadRepository<ContentSourceCategoryEntity, Guid>,
    ICreateRepository<ContentSourceCategoryEntity>, IUpsertRangeRepository<ContentSourceCategoryEntity, Guid>
{
    /// <summary>Gets a source's categories, oldest first.</summary>
    /// <param name="contentSourceId">The source's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source's categories as their closed types; empty when it has none.</returns>
    Task<IReadOnlyList<ContentSourceCategoryEntity>> GetBySourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default);

    /// <summary>Moves routes together while preserving each row's source and external member.</summary>
    /// <param name="categories">The categories to update.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>A success or a <c>ValidationError</c> with nothing written.</returns>
    Task<Result> UpdateRangeAsync(IEnumerable<ContentSourceCategoryEntity> categories, CancellationToken cancellationToken = default);
}
