using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;

/// <summary>Accesses content source categories in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the category root and each source's closed type.</param>
/// <param name="validator">The category's validator, which guards every create and update.</param>
internal sealed class PostgresContentSourceCategoryRepository(ScfdDbContext context, IValidator<ContentSourceCategoryEntity> validator)
    : PostgresContentRepository<ContentSourceCategoryEntity>(context, validator), IContentSourceCategoryRepository
{
    private readonly Dictionary<Type, ContentSourceKey> sources = context.Model.FindEntityType(typeof(ContentSourceCategoryEntity))?
        .GetDerivedTypes().ToDictionary(type => type.ClrType, type => (ContentSourceKey)type.GetDiscriminatorValue()!) ?? [];

    protected override bool IsMapped => sources.Count > 0;

    protected override IQueryable<ContentSourceCategoryEntity> Rows
    {
        get
        {
            ContentSourceKey[] keys = [.. sources.Values];
            return base.Rows.Where(row => keys.Contains(row.ContentSourceKey));
        }
    }

    protected override bool Maps(ContentSourceCategoryEntity row) =>
        sources.TryGetValue(row.GetType(), out var source) && source == row.ContentSourceKey;

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentSourceCategoryEntity>> GetBySourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default) =>
        IsMapped
            ? await Rows.Where(row => row.ContentSourceId == contentSourceId)
                .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken)
            : [];

    /// <inheritdoc />
    public Task<Result> UpdateRangeAsync(IEnumerable<ContentSourceCategoryEntity> categories, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(categories);
        return ApplyAsync(categories as IReadOnlyList<ContentSourceCategoryEntity> ?? [.. categories], cancellationToken);
    }

    protected override string? ChangedIdentity(ContentSourceCategoryEntity stored, ContentSourceCategoryEntity candidate)
    {
        if (stored.ContentSourceId != candidate.ContentSourceId)
            return nameof(candidate.ContentSourceId);
        if (stored.ContentSourceKey != candidate.ContentSourceKey)
            return nameof(candidate.ContentSourceKey);
        return stored.HasSameMember(candidate) ? null : "External";
    }

    protected override void ApplyChanges(ContentSourceCategoryEntity stored, ContentSourceCategoryEntity candidate)
    {
        stored.Route = candidate.Route;
        stored.UpdatedAt = candidate.UpdatedAt;
    }
}
