using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content source settings in the module's store.</summary>
/// <param name="context">The module's context.</param>
/// <param name="validator">The settings' validator, which guards every create and update.</param>
internal sealed class PostgresContentSourceSettingsRepository(ScfdDbContext context, IValidator<ContentSourceSettingsEntity> validator)
    : PostgresContentRepository<ContentSourceSettingsEntity>(context, validator), IContentSourceSettingsRepository
{
    /// <inheritdoc />
    public Task<ContentSourceSettingsEntity?> GetByContentSourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default) =>
        Rows.SingleOrDefaultAsync(settings => settings.ContentSourceId == contentSourceId, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ListContentSourceIdsWithoutSettingsAsync(
        IReadOnlyCollection<Guid> contentSourceIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contentSourceIds);

        Guid[] ids = [.. contentSourceIds];
        if (ids.Length == 0)
            return [];

        var withSettings = await Rows.Where(settings => ids.Contains(settings.ContentSourceId))
            .Select(settings => settings.ContentSourceId).ToListAsync(cancellationToken);

        return [.. ids.Except(withSettings)];
    }

    /// <inheritdoc />
    public Task<Result> UpdateAsync(ContentSourceSettingsEntity entity, CancellationToken cancellationToken = default) =>
        ApplyAsync([entity], cancellationToken);

    protected override string? ChangedIdentity(ContentSourceSettingsEntity stored, ContentSourceSettingsEntity candidate) =>
        stored.ContentSourceId != candidate.ContentSourceId ? nameof(candidate.ContentSourceId) : null;

    protected override void ApplyChanges(ContentSourceSettingsEntity stored, ContentSourceSettingsEntity candidate)
    {
        stored.ModelProcessingModeType = candidate.ModelProcessingModeType;
        stored.RobotsPolicyType = candidate.RobotsPolicyType;
        stored.RetentionClass = candidate.RetentionClass;
        stored.CapabilityPolicy = candidate.CapabilityPolicy;
        stored.CatalogKey = candidate.CatalogKey;
        stored.Status = candidate.Status;
        stored.StateSince = candidate.StateSince;
        stored.UpdatedAt = candidate.UpdatedAt;
    }
}
