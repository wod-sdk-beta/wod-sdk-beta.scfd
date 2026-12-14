using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Repositories;
using WoD.Sdk.Beta.Be.Data.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Repositories;

/// <summary>Accesses content source categories in the consumer's context.</summary>
/// <param name="context">The consumer's context, which maps the category root and each source's closed type.</param>
/// <param name="validator">The category's validator, which guards every create and update.</param>
internal sealed class EfContentSourceCategoryRepository(DbContext context, IValidator<ContentSourceCategoryEntity> validator)
    : EfRepository<ContentSourceCategoryEntity, Guid>(context, validator), IContentSourceCategoryRepository
{
    /// <inheritdoc />
    public override async Task<ContentSourceCategoryEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().SingleOrDefaultAsync(category => category.Id == id, cancellationToken);

    /// <inheritdoc />
    public override async Task<IReadOnlyList<ContentSourceCategoryEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentSourceCategoryEntity>> GetBySourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default) =>
        await Set.AsNoTracking().Where(category => category.ContentSourceId == contentSourceId).OrderBy(category => category.Id).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<Result> UpdateRangeAsync(IEnumerable<ContentSourceCategoryEntity> categories, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(categories);
        var batch = categories as IReadOnlyList<ContentSourceCategoryEntity> ?? [.. categories];
        if (Validator.ValidateEach(batch) is { } invalid)
            return Result.Fail(invalid);

        foreach (var category in batch.Where(category => Context.Entry(category).State == EntityState.Detached))
            Set.Update(category);

        await Context.SaveChangesAsync(cancellationToken);
        return Result.Ok();
    }
}
