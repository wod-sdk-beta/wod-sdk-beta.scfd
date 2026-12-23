using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content sources. Deregistration keeps the row and its identity.</summary>
/// <remarks>Writes only through <c>UpsertRangeAsync</c>.</remarks>
internal interface IContentSourceRepository : IReadRepository<ContentSourceEntity, Guid>,
    IUpsertRangeRepository<ContentSourceEntity, Guid>;
