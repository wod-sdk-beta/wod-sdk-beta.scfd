using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content sources. Deregistration keeps the row and its identity.</summary>
internal interface IContentSourceRepository : IReadRepository<ContentSourceEntity, Guid>,
    ICreateRepository<ContentSourceEntity>, IUpdateRepository<ContentSourceEntity>,
    IUpsertRangeRepository<ContentSourceEntity, Guid>
{
    /// <summary>Gets the source that holds a key.</summary>
    /// <param name="key">The source's key.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source, or none when no source holds the key.</returns>
    Task<ContentSourceEntity?> GetByKeyAsync(ContentSourceKey key, CancellationToken cancellationToken = default);

    /// <summary>Gets the sources a publisher runs, oldest first.</summary>
    /// <param name="contentPublisherId">The publisher's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher's sources; empty when it runs none.</returns>
    Task<IReadOnlyList<ContentSourceEntity>> GetByPublisherIdAsync(Guid contentPublisherId, CancellationToken cancellationToken = default);
}
