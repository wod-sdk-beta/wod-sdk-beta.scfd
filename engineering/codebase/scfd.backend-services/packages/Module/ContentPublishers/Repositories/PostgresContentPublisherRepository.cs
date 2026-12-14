using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

/// <summary>Accesses content publishers in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the publishers.</param>
/// <param name="validator">The publisher's validator, which guards every create and update.</param>
internal sealed class PostgresContentPublisherRepository(ScfdDbContext context, IValidator<ContentPublisherEntity> validator)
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
