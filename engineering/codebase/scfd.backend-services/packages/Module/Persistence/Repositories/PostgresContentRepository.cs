using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Repositories;
using WoD.Sdk.Beta.Be.Data.Extensions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;

/// <summary>Reads detached rows and applies accepted changes to the stored instances.</summary>
/// <typeparam name="TEntity">A retained content row.</typeparam>
/// <param name="context">The SCFD context.</param>
/// <param name="validator">The row validator.</param>
internal abstract class PostgresContentRepository<TEntity>(ScfdDbContext context, IValidator<TEntity> validator)
    : IReadRepository<TEntity, Guid>, ICreateRepository<TEntity>
    where TEntity : class, IEntityWithId<Guid>
{
    private readonly EfRepository<TEntity, Guid> writer = new(context, validator);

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

    /// <inheritdoc />
    public async Task<Result<TEntity>> CreateAsync(TEntity entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        if (CandidateError(entity) is { } error)
            return Result<TEntity>.Fail(error);

        try
        {
            return await writer.CreateAsync(entity, cancellationToken);
        }
        finally
        {
            context.Entry(entity).State = EntityState.Detached;
        }
    }

    /// <inheritdoc />
    public async Task<Result> CreateRangeAsync(IEnumerable<TEntity> entities, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);
        var batch = entities as IReadOnlyList<TEntity> ?? [.. entities];
        if (BatchError(batch) is { } error)
            return Result.Fail(error);

        try
        {
            return await writer.CreateRangeAsync(batch, cancellationToken);
        }
        finally
        {
            foreach (var row in batch)
                context.Entry(row).State = EntityState.Detached;
        }
    }

    /// <summary>Checks whether this host maps the supplied row.</summary>
    /// <param name="row">The candidate.</param>
    /// <returns>Whether the row belongs to this host's model.</returns>
    protected virtual bool Maps(TEntity row) => IsMapped;

    /// <summary>Names a changed identity field before any update is applied.</summary>
    /// <param name="stored">The row in the store.</param>
    /// <param name="candidate">The proposed row.</param>
    /// <returns>The field name, or null when the identity matches.</returns>
    protected abstract string? ChangedIdentity(TEntity stored, TEntity candidate);

    /// <summary>Copies only the mutable properties of a validated row.</summary>
    /// <param name="stored">The tracked target.</param>
    /// <param name="candidate">The proposed row.</param>
    protected abstract void ApplyChanges(TEntity stored, TEntity candidate);

    /// <summary>Validates every proposed change and saves the accepted fields together.</summary>
    /// <param name="batch">The proposed rows.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>Success or a validation failure.</returns>
    protected async Task<Result> ApplyAsync(IReadOnlyList<TEntity> batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (batch.Count == 0)
            return Result.Ok();
        if (BatchError(batch) is { } error)
            return Result.Fail(error);
        if ((batch.Count == 1 ? validator.Validate(batch[0]) : validator.ValidateEach(batch)) is { } invalid)
            return Result.Fail(invalid);

        if (!context.ChangeTracker.AutoDetectChangesEnabled)
            context.ChangeTracker.DetectChanges();
        if (context.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Save pending changes before applying content updates.");

        var ids = batch.Select(row => row.Id).ToArray();
        var stored = await Rows.IgnoreAutoIncludes().AsNoTracking().Where(row => ids.Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, cancellationToken);
        foreach (var candidate in batch)
        {
            if (!stored.TryGetValue(candidate.Id, out var row))
                return Result.Fail(Invalid(nameof(candidate.Id), "The content row does not exist in this host."));
            if (ChangedIdentity(row, candidate) is { } property)
                return Result.Fail(Invalid(property, "A stored identity cannot change."));
        }

        if (context.ChangeTracker.Entries<TEntity>().Any(entry => stored.ContainsKey(entry.Entity.Id)))
            throw new InvalidOperationException("Apply changes to the tracked row or use a fresh content repository scope.");

        // An outer transaction can still roll back after SaveChanges. A retry must read the database again.
        try
        {
            foreach (var candidate in batch)
            {
                var target = stored[candidate.Id];
                context.Entry(target).State = EntityState.Unchanged;
                ApplyChanges(target, candidate);
            }
            if (!context.ChangeTracker.AutoDetectChangesEnabled)
                context.ChangeTracker.DetectChanges();
            await context.SaveChangesAsync(cancellationToken);
            return Result.Ok();
        }
        finally
        {
            foreach (var row in stored.Values)
                context.Entry(row).State = EntityState.Detached;
        }
    }

    private ValidationError? BatchError(IReadOnlyList<TEntity> batch)
    {
        HashSet<Guid> ids = [];
        foreach (var row in batch)
        {
            ArgumentNullException.ThrowIfNull(row);
            if (!ids.Add(row.Id))
                return Invalid(nameof(row.Id), "Supply each content row once.");
            if (CandidateError(row) is { } error)
                return error;
        }
        return null;
    }

    private ValidationError? CandidateError(TEntity row)
    {
        if (!Maps(row))
            return Invalid(nameof(row.Id), "This host does not map the supplied content row.");
        return context.Entry(row).State == EntityState.Detached
            ? null
            : Invalid(nameof(row.Id), "Supply a detached content row.");
    }

    private static ValidationError Invalid(string property, string message) =>
        ValidationError.From([new FieldError { Property = property, Code = "ContentRow", Message = message }]);
}
