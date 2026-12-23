using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content sources. A row stays, with its identity, when its package is not loaded.</summary>
/// <remarks>Writes only through <c>UpsertRangeAsync</c>.</remarks>
internal interface IContentSourceRepository : IReadRepository<ContentSourceEntity, Guid>,
    IUpsertRangeRepository<ContentSourceEntity, Guid>;
