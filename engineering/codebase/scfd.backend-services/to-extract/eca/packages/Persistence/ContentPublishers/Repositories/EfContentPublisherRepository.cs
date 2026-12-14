using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;

/// <summary>Accesses content publishers in the consumer's context.</summary>
/// <param name="context">The consumer's context, which maps the publishers.</param>
/// <param name="validator">The publisher's validator, which guards every create and update.</param>
internal sealed class EfContentPublisherRepository(DbContext context, IValidator<ContentPublisherEntity> validator)
    : EfRepository<ContentPublisherEntity, Guid>(context, validator), IContentPublisherRepository
{
    /// <inheritdoc />
    public override async Task<ContentPublisherEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().SingleOrDefaultAsync(publisher => publisher.Id == id, cancellationToken);

    /// <inheritdoc />
    public override async Task<IReadOnlyList<ContentPublisherEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken = default) =>
        Set.AsNoTracking().SingleOrDefaultAsync(publisher => publisher.Key == key, cancellationToken);
}
