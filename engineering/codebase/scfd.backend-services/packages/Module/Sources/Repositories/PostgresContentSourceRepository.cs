using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content sources in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the sources.</param>
/// <param name="validator">The source's validator, which guards every create and update.</param>
internal sealed class PostgresContentSourceRepository(ScfdDbContext context, IValidator<ContentSourceEntity> validator)
    : PostgresContentRepository<ContentSourceEntity>(context, validator), IContentSourceRepository
{
    /// <inheritdoc />
    public Task<ContentSourceEntity?> GetByKeyAsync(ContentSourceKey key, CancellationToken cancellationToken = default) =>
        Rows.SingleOrDefaultAsync(row => row.Key == key, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentSourceEntity>> GetByPublisherIdAsync(Guid contentPublisherId, CancellationToken cancellationToken = default) =>
        await Rows.Where(row => row.ContentPublisherId == contentPublisherId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<Result> UpdateAsync(ContentSourceEntity entity, CancellationToken cancellationToken = default) =>
        ApplyAsync([entity], cancellationToken);

    protected override string? ChangedIdentity(ContentSourceEntity stored, ContentSourceEntity candidate)
    {
        if (stored.Key != candidate.Key)
            return nameof(candidate.Key);
        if (stored.ContentPublisherId != candidate.ContentPublisherId)
            return nameof(candidate.ContentPublisherId);
        if (stored.ContentPublisherKey != candidate.ContentPublisherKey)
            return nameof(candidate.ContentPublisherKey);
        if (stored.PlatformInstanceType != candidate.PlatformInstanceType)
            return nameof(candidate.PlatformInstanceType);
        return stored.Url.AbsoluteUri != candidate.Url.AbsoluteUri ? nameof(candidate.Url) : null;
    }

    protected override void ApplyChanges(ContentSourceEntity stored, ContentSourceEntity candidate)
    {
        stored.Name = candidate.Name;
        stored.ReadMethod = candidate.ReadMethod;
        stored.IsRegistered = candidate.IsRegistered;
        stored.UpdatedAt = candidate.UpdatedAt;
    }
}
