using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Repositories;

/// <summary>Accesses content source categories, which are never deleted: a retired member keeps its row.</summary>
public interface IContentSourceCategoryRepository : IRepository<ContentSourceCategoryEntity, Guid>
{
    /// <summary>Gets a source's categories, oldest first.</summary>
    /// <param name="contentSourceId">The source's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source's categories as their closed types; empty when it has none.</returns>
    Task<IReadOnlyList<ContentSourceCategoryEntity>> GetBySourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default);

    /// <summary>Persists changes to several categories at once, or none when one of them is invalid.</summary>
    /// <param name="categories">The categories to update.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>A success, or the first invalid category's <c>ValidationError</c> with nothing written.</returns>
    Task<Result> UpdateRangeAsync(IEnumerable<ContentSourceCategoryEntity> categories, CancellationToken cancellationToken = default);
}
