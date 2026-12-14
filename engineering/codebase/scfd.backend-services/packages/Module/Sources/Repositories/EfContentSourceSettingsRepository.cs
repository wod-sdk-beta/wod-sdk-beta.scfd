using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content source settings in the module's store.</summary>
/// <param name="context">The module's context.</param>
/// <param name="validator">The settings' validator, which guards every create and update.</param>
internal sealed class EfContentSourceSettingsRepository(ScfdDbContext context, IValidator<ContentSourceSettingsEntity> validator)
    : EfRepository<ContentSourceSettingsEntity, Guid>(context, validator), IContentSourceSettingsRepository
{
    /// <inheritdoc />
    public override async Task<ContentSourceSettingsEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().SingleOrDefaultAsync(settings => settings.Id == id, cancellationToken);

    /// <inheritdoc />
    public override async Task<IReadOnlyList<ContentSourceSettingsEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<ContentSourceSettingsEntity?> GetByContentSourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default) =>
        Set.AsNoTracking().SingleOrDefaultAsync(settings => settings.ContentSourceId == contentSourceId, cancellationToken);
}
