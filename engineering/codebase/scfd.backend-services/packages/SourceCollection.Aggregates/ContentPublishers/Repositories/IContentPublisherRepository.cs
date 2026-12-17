using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

/// <summary>Accesses content publishers. Deregistration keeps the row and its identity.</summary>
/// <remarks>Use <c>CreateAsync</c> to insert one publisher or <c>CreateRangeAsync</c> to insert a batch.</remarks>
internal interface IContentPublisherRepository : IReadRepository<ContentPublisherEntity, Guid>,
    ICreateRepository<ContentPublisherEntity>, IUpdateRepository<ContentPublisherEntity>,
    IUpsertRangeRepository<ContentPublisherEntity, Guid>
{
    /// <summary>Gets the publisher that holds a key.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher, or none when no publisher holds the key.</returns>
    Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken = default);
}
