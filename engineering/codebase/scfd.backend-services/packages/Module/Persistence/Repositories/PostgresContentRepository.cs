using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.Abstractions;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;

/// <summary>Reads detached rows of the content tables.</summary>
/// <typeparam name="TEntity">A retained content row.</typeparam>
/// <param name="context">The SCFD context.</param>
internal abstract class PostgresContentRepository<TEntity>(ScfdDbContext context)
    : IReadRepository<TEntity, Guid>
    where TEntity : class, IEntityWithId<Guid>
{
    /// <summary>Gets whether this host maps any rows of the repository.</summary>
    protected virtual bool IsMapped => true;

    /// <summary>Gets the query scoped to the rows this host maps.</summary>
    protected virtual IQueryable<TEntity> Rows => context.Set<TEntity>().AsNoTracking();

    /// <inheritdoc />
    public Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        IsMapped ? Rows.SingleOrDefaultAsync(row => row.Id == id, cancellationToken) : Task.FromResult<TEntity?>(null);

    /// <inheritdoc />
    public async Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken cancellationToken = default) =>
        IsMapped ? await Rows.ToListAsync(cancellationToken) : [];

    /// <inheritdoc />
    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) =>
        IsMapped ? Rows.AnyAsync(row => row.Id == id, cancellationToken) : Task.FromResult(false);

    /// <inheritdoc />
    public Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        IsMapped ? Rows.CountAsync(cancellationToken) : Task.FromResult(0);

    /// <summary>Checks whether this host maps the supplied row.</summary>
    /// <param name="row">The candidate.</param>
    /// <returns>Whether the row belongs to this host's model.</returns>
    protected virtual bool Maps(TEntity row) => IsMapped;
}
