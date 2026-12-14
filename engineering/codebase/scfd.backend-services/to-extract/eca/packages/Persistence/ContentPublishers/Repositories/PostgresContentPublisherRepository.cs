using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;

/// <summary>Accesses content publishers in the consumer's context.</summary>
/// <param name="context">The consumer's context, which maps the publishers.</param>
/// <param name="validator">The publisher's validator, which guards every create and update.</param>
internal sealed class PostgresContentPublisherRepository(DbContext context, IValidator<ContentPublisherEntity> validator)
    : PostgresContentRepository<ContentPublisherEntity>(context, validator), IContentPublisherRepository
{
    /// <inheritdoc />
    public Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken = default) =>
        Rows.SingleOrDefaultAsync(row => row.Key == key, cancellationToken);

    /// <inheritdoc />
    public Task<Result> UpdateAsync(ContentPublisherEntity entity, CancellationToken cancellationToken = default) =>
        ApplyAsync([entity], cancellationToken);

    protected override string? ChangedIdentity(ContentPublisherEntity stored, ContentPublisherEntity candidate) =>
        stored.Key != candidate.Key ? nameof(candidate.Key) : null;

    protected override void ApplyChanges(ContentPublisherEntity stored, ContentPublisherEntity candidate)
    {
        stored.Name = candidate.Name;
        stored.Description = candidate.Description;
        stored.LogoFileId = candidate.LogoFileId;
        stored.IsRegistered = candidate.IsRegistered;
        stored.UpdatedAt = candidate.UpdatedAt;
    }
}
