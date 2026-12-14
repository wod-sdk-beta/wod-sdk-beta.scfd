using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Repositories;

/// <summary>Accesses content sources in the consumer's context.</summary>
/// <param name="context">The consumer's context, which maps the sources.</param>
/// <param name="validator">The source's validator, which guards every create and update.</param>
internal sealed class EfContentSourceRepository(DbContext context, IValidator<ContentSourceEntity> validator)
    : EfRepository<ContentSourceEntity, Guid>(context, validator), IContentSourceRepository
{
    /// <inheritdoc />
    public override async Task<ContentSourceEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().SingleOrDefaultAsync(source => source.Id == id, cancellationToken);

    /// <inheritdoc />
    public override async Task<IReadOnlyList<ContentSourceEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<ContentSourceEntity?> GetByKeyAsync(ContentSourceKey key, CancellationToken cancellationToken = default) =>
        Set.AsNoTracking().SingleOrDefaultAsync(source => source.Key == key, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentSourceEntity>> GetByPublisherIdAsync(Guid contentPublisherId, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().Where(source => source.ContentPublisherId == contentPublisherId).OrderBy(source => source.Id).ToListAsync(cancellationToken);
}
