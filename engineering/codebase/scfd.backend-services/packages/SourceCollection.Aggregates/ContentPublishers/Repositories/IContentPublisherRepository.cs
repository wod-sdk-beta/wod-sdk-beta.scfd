using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

/// <summary>Accesses content publishers. A row stays, with its identity, when its package is not loaded.</summary>
/// <remarks>Writes only through <c>UpsertRangeAsync</c>.</remarks>
internal interface IContentPublisherRepository : IReadRepository<ContentPublisherEntity, Guid>,
    IUpsertRangeRepository<ContentPublisherEntity, Guid>
{
    /// <summary>Gets the publisher that holds a key.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher, or none when no publisher holds the key.</returns>
    Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken = default);
}
