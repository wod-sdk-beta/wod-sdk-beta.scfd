using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.Abstractions;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Repositories;

/// <summary>Accesses detached rows of one table by their id.</summary>
/// <typeparam name="TEntity">The table's entity.</typeparam>
/// <param name="context">The context that maps the table.</param>
public abstract class PostgresReadRepository<TEntity>(DbContext context) : IReadRepository<TEntity, Guid>
    where TEntity : class, IEntityWithId<Guid>
{
    /// <summary>Gets whether this host maps any rows of the repository.</summary>
    protected virtual bool IsMapped => true;

    /// <summary>Gets the query scoped to the rows this host maps.</summary>
    protected virtual IQueryable<TEntity> Rows => context.Set<TEntity>().AsNoTracking();

    /// <inheritdoc />
    public Task<TEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return IsMapped
            ? Rows.SingleOrDefaultAsync(row => row.Id == id, cancellationToken)
            : Task.FromResult<TEntity?>(null);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return IsMapped ? await Rows.ToListAsync(cancellationToken) : [];
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return IsMapped ? Rows.AnyAsync(row => row.Id == id, cancellationToken) : Task.FromResult(false);
    }

    /// <inheritdoc />
    public Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        return IsMapped ? Rows.CountAsync(cancellationToken) : Task.FromResult(0);
    }
}
