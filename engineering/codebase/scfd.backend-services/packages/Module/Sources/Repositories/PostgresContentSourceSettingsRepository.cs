using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content source settings in the module's store.</summary>
/// <param name="context">The module's context.</param>
/// <param name="validator">The settings' validator, which guards every create and update.</param>
internal sealed class PostgresContentSourceSettingsRepository(ScfdDbContext context, IValidator<ContentSourceSettingsEntity> validator)
    : PostgresContentRepository<ContentSourceSettingsEntity>(context), IContentSourceSettingsRepository
{
    private readonly ScfdDbContext store = context;

    private readonly IValidator<ContentSourceSettingsEntity> rowValidator = validator;

    private readonly EfRepository<ContentSourceSettingsEntity, Guid> writer = new(context, validator);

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
    public async Task<Result<ContentSourceSettingsEntity>> CreateAsync(ContentSourceSettingsEntity entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        if (DetachedError(entity) is { } error)
            return Result<ContentSourceSettingsEntity>.Fail(error);

        try
        {
            return await writer.CreateAsync(entity, cancellationToken);
        }
        finally
        {
            store.Entry(entity).State = EntityState.Detached;
        }
    }

    /// <inheritdoc />
    public async Task<Result> CreateRangeAsync(IEnumerable<ContentSourceSettingsEntity> entities, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        var batch = entities as IReadOnlyList<ContentSourceSettingsEntity> ?? [.. entities];
        if (BatchError(batch) is { } error)
            return Result.Fail(error);

        try
        {
            return await writer.CreateRangeAsync(batch, cancellationToken);
        }
        finally
        {
            foreach (var row in batch)
                store.Entry(row).State = EntityState.Detached;
        }
    }

    /// <inheritdoc />
    public async Task<Result> UpdateAsync(ContentSourceSettingsEntity entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        if (DetachedError(entity) is { } error)
            return Result.Fail(error);
        if (rowValidator.Validate(entity) is { } invalid)
            return Result.Fail(invalid);

        if (!store.ChangeTracker.AutoDetectChangesEnabled)
            store.ChangeTracker.DetectChanges();
        if (store.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Save pending changes before applying content updates.");

        var stored = await Rows.IgnoreAutoIncludes().AsNoTracking().SingleOrDefaultAsync(row => row.Id == entity.Id, cancellationToken);
        if (stored is null)
            return Result.Fail(Invalid(nameof(entity.Id), "The content row does not exist in this host."));
        if (stored.ContentSourceId != entity.ContentSourceId)
            return Result.Fail(Invalid(nameof(entity.ContentSourceId), "A stored identity cannot change."));
        if (store.ChangeTracker.Entries<ContentSourceSettingsEntity>().Any(entry => entry.Entity.Id == stored.Id))
            throw new InvalidOperationException("Apply changes to the tracked row or use a fresh content repository scope.");

        // An outer transaction can still roll back after SaveChanges. A retry must read the database again.
        try
        {
            store.Entry(stored).State = EntityState.Unchanged;
            stored.ModelProcessingModeType = entity.ModelProcessingModeType;
            stored.RobotsPolicyType = entity.RobotsPolicyType;
            stored.RetentionClass = entity.RetentionClass;
            stored.CapabilityPolicy = entity.CapabilityPolicy;
            stored.CatalogKey = entity.CatalogKey;
            stored.Status = entity.Status;
            stored.StateSince = entity.StateSince;
            stored.UpdatedAt = entity.UpdatedAt;
            if (!store.ChangeTracker.AutoDetectChangesEnabled)
                store.ChangeTracker.DetectChanges();
            await store.SaveChangesAsync(cancellationToken);
            return Result.Ok();
        }
        finally
        {
            store.Entry(stored).State = EntityState.Detached;
        }
    }

    /// <inheritdoc />
    public async Task<Result> UpdateModelProcessingModeAsync(Guid contentSourceId, ModelProcessingModeType modelProcessingModeType,
        DateTimeOffset updatedAt, CancellationToken cancellationToken = default)
    {
        if (!Enum.IsDefined(modelProcessingModeType))
            return Result.Fail(Invalid(nameof(ContentSourceSettingsEntity.ModelProcessingModeType), "Supply a defined mode."));

        // One statement over the operator's columns: writing a read row back would undo a concurrent catalog stamp.
        var written = await Rows.Where(settings => settings.ContentSourceId == contentSourceId).ExecuteUpdateAsync(setters => setters
            .SetProperty(settings => settings.ModelProcessingModeType, modelProcessingModeType)
            .SetProperty(settings => settings.UpdatedAt, updatedAt), cancellationToken);

        return written == 0 ? Result.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId)) : Result.Ok();
    }

    private ValidationError? BatchError(IReadOnlyList<ContentSourceSettingsEntity> batch)
    {
        HashSet<Guid> ids = [];
        foreach (var row in batch)
        {
            ArgumentNullException.ThrowIfNull(row);
            if (!ids.Add(row.Id))
                return Invalid(nameof(row.Id), "Supply each content row once.");
            if (DetachedError(row) is { } error)
                return error;
        }

        return null;
    }

    private ValidationError? DetachedError(ContentSourceSettingsEntity row) =>
        store.Entry(row).State == EntityState.Detached ? null : Invalid(nameof(row.Id), "Supply a detached content row.");

    private static ValidationError Invalid(string property, string message) =>
        ValidationError.From([new FieldError { Property = property, Code = "ContentRow", Message = message }]);
}
