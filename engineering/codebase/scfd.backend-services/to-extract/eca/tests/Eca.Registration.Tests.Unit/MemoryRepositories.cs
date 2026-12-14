using System.Diagnostics.CodeAnalysis;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace Eca.Registration.Tests.Unit;

/// <summary>Holds rows in a list and counts the writes.</summary>
internal abstract class MemoryRepository<T> : IRepository<T, Guid>
    where T : class, IEntityWithId<Guid>
{
    public List<T> Rows { get; } = [];

    public int Writes { get; private set; }

    public Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Rows.SingleOrDefault(row => row.Id == id));

    public Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<T>>([.. Rows]);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Rows.Any(row => row.Id == id));

    public Task<int> CountAsync(CancellationToken cancellationToken = default) => Task.FromResult(Rows.Count);

    public Task<Result<T>> CreateAsync(T entity, CancellationToken cancellationToken = default)
    {
        Rows.Add(entity);
        Writes++;
        return Task.FromResult(Result<T>.Ok(entity));
    }

    public Task<Result> CreateRangeAsync(IEnumerable<T> entities, CancellationToken cancellationToken = default)
    {
        Rows.AddRange(entities);
        Writes++;
        return Task.FromResult(Result.Ok());
    }

    public Task<Result> UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        Rows[Rows.FindIndex(row => row.Id == entity.Id)] = entity;
        Writes++;
        return Task.FromResult(Result.Ok());
    }

    public Task<Result> DeleteAsync(T entity, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<Result<bool>> DeleteByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}

internal sealed class MemoryContentPublisherRepository : MemoryRepository<ContentPublisherEntity>, IContentPublisherRepository
{
    public Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken = default) =>
        Task.FromResult(Rows.SingleOrDefault(row => row.Key == key));
}

internal sealed class MemoryContentSourceRepository : MemoryRepository<ContentSourceEntity>, IContentSourceRepository
{
    public Task<ContentSourceEntity?> GetByKeyAsync(ContentSourceKey key, CancellationToken cancellationToken = default) =>
        Task.FromResult(Rows.SingleOrDefault(row => row.Key == key));

    public Task<IReadOnlyList<ContentSourceEntity>> GetByPublisherIdAsync(Guid contentPublisherId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContentSourceEntity>>([.. Rows.Where(row => row.ContentPublisherId == contentPublisherId)]);
}

internal sealed class MemoryContentSourceCategoryRepository : MemoryRepository<ContentSourceCategoryEntity>, IContentSourceCategoryRepository
{
    public Task<IReadOnlyList<ContentSourceCategoryEntity>> GetBySourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContentSourceCategoryEntity>>([.. Rows.Where(row => row.ContentSourceId == contentSourceId)]);

    public async Task<Result> UpdateRangeAsync(IEnumerable<ContentSourceCategoryEntity> categories, CancellationToken cancellationToken = default)
    {
        foreach (var category in categories)
            await UpdateAsync(category, cancellationToken);
        return Result.Ok();
    }
}
