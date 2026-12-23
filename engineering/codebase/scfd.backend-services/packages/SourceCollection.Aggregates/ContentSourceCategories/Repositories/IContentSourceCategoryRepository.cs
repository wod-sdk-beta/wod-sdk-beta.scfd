using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;

/// <summary>Accesses content source categories, which are never deleted: a retired member keeps its row.</summary>
/// <remarks>Writes only through <c>UpsertRangeAsync</c>.</remarks>
internal interface IContentSourceCategoryRepository : IReadRepository<ContentSourceCategoryEntity, Guid>,
    IUpsertRangeRepository<ContentSourceCategoryEntity, Guid>;
