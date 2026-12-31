using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Repositories;
using WoD.Sdk.Beta.Be.Data.Ranges;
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
/// <param name="validator">The settings' validator, which guards every create.</param>
internal sealed class PostgresContentSourceSettingsRepository(ScfdDbContext context, IValidator<ContentSourceSettingsEntity> validator)
    : PostgresContentRepository<ContentSourceSettingsEntity>(context), IContentSourceSettingsRepository
{
    private readonly ScfdDbContext _context = context;

    private readonly EfRepository<ContentSourceSettingsEntity, Guid> _writer = new(context, validator);

    /// <inheritdoc />
    public Task<ContentSourceSettingsEntity?> GetByContentSourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default) =>
        Rows.SingleOrDefaultAsync(settings => settings.ContentSourceId == contentSourceId, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> GetContentSourceIdsWithoutSettingsAsync(
        IReadOnlyCollection<Guid> contentSourceIds,
        CancellationToken cancellationToken = default)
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
    public async Task<Result> CreateRangeAsync(IEnumerable<ContentSourceSettingsEntity> entities, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        var batch = entities as IReadOnlyList<ContentSourceSettingsEntity> ?? [.. entities];
        if (BatchError(batch) is { } error)
            return Result.Fail(error);

        try
        {
            return await _writer.CreateRangeAsync(batch, cancellationToken);
        }
        finally
        {
            foreach (var row in batch)
                _context.Entry(row).State = EntityState.Detached;
        }
    }

    /// <inheritdoc />
    public async Task<Result> UpdateModelProcessingModeAsync(
        Guid contentSourceId,
        ModelProcessingModeType modelProcessingModeType,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default)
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
        var repeated = batch.Index().Where(static item => item.Item is not null)
            .Select(static item => (item.Index, item.Item.Id)).RepeatedIndices();
        for (var index = 0; index < batch.Count; index++)
        {
            var row = batch[index];
            ArgumentNullException.ThrowIfNull(row);
            if (repeated.Contains(index))
                return Invalid(nameof(row.Id), "Supply each content row once.");
            if (DetachedError(row) is { } error)
                return error;
        }

        return null;
    }

    private ValidationError? DetachedError(ContentSourceSettingsEntity row) =>
        _context.Entry(row).State == EntityState.Detached ? null : Invalid(nameof(row.Id), "Supply a detached content row.");

    private static ValidationError Invalid(string property, string message) =>
        ValidationError.From([new FieldError { Property = property, Code = "ContentRow", Message = message }]);
}
