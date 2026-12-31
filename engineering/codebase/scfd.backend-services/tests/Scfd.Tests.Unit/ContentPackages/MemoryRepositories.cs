using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Ranges;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Validators;

namespace Scfd.Tests.Unit.ContentPackages;

using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);

/// <summary>Holds rows in a list, records each upsert's range and counts the writes.</summary>
internal abstract class MemoryRepository<T> : IReadRepository<T, Guid>, ICreateRepository<T>, IUpsertRangeRepository<T, Guid>
    where T : class, IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    public List<T> Rows { get; } = [];

    public int Writes { get; private set; }

    /// <summary>Gets the range each upsert call received, in call order.</summary>
    public List<IReadOnlyList<T>> UpsertCalls { get; } = [];

    /// <summary>Gets or sets an error that fails each upsert as a whole, as a violated constraint does.</summary>
    public AppError? UpsertError { get; set; }

    /// <summary>Gets the clock that stamps upserted rows.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    public Task<T?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(Detached(Rows.SingleOrDefault(row => row.Id == id)));

    public Task<IReadOnlyList<T>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<T>>([.. Rows.Select(Copy)]);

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

    /// <summary>Upserts by key as the store does, counting one write when any row changed.</summary>
    /// <remarks>Publisher names, source addresses, stored parents and category routes go unchecked here.</remarks>
    public Task<Result<IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
        IReadOnlyList<RangeWriteFailureModel>>> UpsertRangeAsync(
        IReadOnlyList<T> entities,
        UpsertRangeOptions options = default,
        CancellationToken cancellationToken = default)
    {
        UpsertCalls.Add([.. entities]);
        if (UpsertError is not null)
            return Task.FromResult(UpsertRangeResultFactory.Fail<Guid>(entities.Count, [RangeWriteFailureModel.Write(UpsertError)]));

        var (validIndices, rejections) = Validate(entities, options, cancellationToken);
        if (rejections.Count > 0 && options.ValidationProcessingMethod == RangeProcessingMethod.Atomic)
            return Task.FromResult(UpsertRangeResultFactory.Fail<Guid>(entities.Count, rejections));

        var now = Clock.GetUtcNow();
        List<T> next = [.. Rows];
        List<(int InputIndex, UpsertOutcomeModel<Guid> Outcome)> outcomes = [];
        List<IndexedRangeWriteFailureModel> conflicts = [];
        foreach (var index in validIndices)
        {
            var proposed = entities[index];
            var position = next.FindIndex(stored => HasSameKey(stored, proposed));
            if (position >= 0 && IdentityError(next[position], proposed) is { } error)
            {
                conflicts.Add(RangeWriteFailureModel.Write(error, index));
                continue;
            }

            var row = position < 0 ? Copy(proposed) : Merge(next[position], proposed);
            var action = position < 0 ? UpsertActionType.Inserted
                : row.Equals(next[position]) ? UpsertActionType.Unchanged : UpsertActionType.Updated;
            outcomes.Add((index, new() { ActionType = action, StoredValue = row.Id }));
            if (action == UpsertActionType.Unchanged)
                continue;

            row.UpdatedAt = now;
            if (action == UpsertActionType.Updated)
            {
                next[position] = row;
                continue;
            }

            row.CreatedAt = now;
            next.Add(row);
        }

        if (conflicts.Count > 0)
            return Task.FromResult(UpsertRangeResultFactory.Fail<Guid>(
                entities.Count, [.. rejections.Concat(conflicts).OrderBy(failure => failure.InputIndex)]));

        if (outcomes.Any(item => item.Outcome.ActionType != UpsertActionType.Unchanged))
        {
            Rows.Clear();
            Rows.AddRange(next);
            Writes++;
        }

        return Task.FromResult(UpsertRangeResultFactory.Complete(entities.Count, outcomes, rejections, options));
    }

    /// <summary>Copies a stored row for a read, so a caller's edit never reaches the store.</summary>
    protected T? Detached(T? row) => row is null ? null : Copy(row);

    /// <summary>Validates the range with the rules the store applies.</summary>
    protected abstract RangeValidation Validate(
        IReadOnlyList<T> entities,
        UpsertRangeOptions options,
        CancellationToken cancellationToken);

    /// <summary>Checks whether a proposed row targets a stored one.</summary>
    protected abstract bool HasSameKey(T stored, T proposed);

    /// <summary>Returns the conflict of a proposed row that changes a stored identity, or null.</summary>
    protected abstract AppError? IdentityError(T stored, T proposed);

    /// <summary>Copies a row, so neither the input nor the stored one is shared.</summary>
    protected abstract T Copy(T proposed);

    /// <summary>Copies the stored row with the proposed mutable values.</summary>
    protected abstract T Merge(T stored, T proposed);
}

internal sealed class MemoryContentPublisherRepository : MemoryRepository<ContentPublisherEntity>, IContentPublisherRepository
{
    public Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken = default) =>
        Task.FromResult(Detached(Rows.SingleOrDefault(row => row.Key == key)));

    protected override RangeValidation Validate(
        IReadOnlyList<ContentPublisherEntity> entities,
        UpsertRangeOptions options,
        CancellationToken cancellationToken) =>
        UpsertRangeValidator.Validate<ContentPublisherEntity, Guid, OrganizationKey>(
            entities, new FluentValidationAdapter<ContentPublisherEntity>([new ContentPublisherValidator()]), static row => row.Key,
            nameof(ContentPublisherEntity.Key), static _ => null, options, cancellationToken);

    protected override bool HasSameKey(ContentPublisherEntity stored, ContentPublisherEntity proposed) => stored.Key == proposed.Key;

    protected override AppError? IdentityError(ContentPublisherEntity stored, ContentPublisherEntity proposed) => null;

    protected override ContentPublisherEntity Copy(ContentPublisherEntity proposed) => proposed with { };

    protected override ContentPublisherEntity Merge(ContentPublisherEntity stored, ContentPublisherEntity proposed) => stored with
    {
        Name = proposed.Name,
        Description = proposed.Description,
        LogoFileId = proposed.LogoFileId,
    };
}

internal sealed class MemoryContentSourceRepository : MemoryRepository<ContentSourceEntity>, IContentSourceRepository
{
    protected override RangeValidation Validate(
        IReadOnlyList<ContentSourceEntity> entities,
        UpsertRangeOptions options,
        CancellationToken cancellationToken) =>
        UpsertRangeValidator.Validate<ContentSourceEntity, Guid, ContentSourceKey>(
            entities, new FluentValidationAdapter<ContentSourceEntity>([new ContentSourceValidator()]), static row => row.Key,
            nameof(ContentSourceEntity.Key), static _ => null, options, cancellationToken);

    protected override bool HasSameKey(ContentSourceEntity stored, ContentSourceEntity proposed) => stored.Key == proposed.Key;

    protected override AppError? IdentityError(ContentSourceEntity stored, ContentSourceEntity proposed)
    {
        List<string> changed = [];
        if (stored.ContentPublisherId != proposed.ContentPublisherId)
            changed.Add(nameof(proposed.ContentPublisherId));
        if (stored.ContentPublisherKey != proposed.ContentPublisherKey)
            changed.Add(nameof(proposed.ContentPublisherKey));
        if (stored.PlatformInstanceType != proposed.PlatformInstanceType)
            changed.Add(nameof(proposed.PlatformInstanceType));
        if (stored.Url.AbsoluteUri != proposed.Url.AbsoluteUri)
            changed.Add(nameof(proposed.Url));
        return changed.Count == 0 ? null : ContentSourceSyncErrors.ImmutableFieldsChanged(proposed.Key.Value, changed);
    }

    protected override ContentSourceEntity Copy(ContentSourceEntity proposed) => proposed with { };

    protected override ContentSourceEntity Merge(ContentSourceEntity stored, ContentSourceEntity proposed) => stored with
    {
        Name = proposed.Name,
        ReadMethod = proposed.ReadMethod,
    };
}

internal sealed class MemoryContentSourceCategoryRepository : MemoryRepository<ContentSourceCategoryEntity>, IContentSourceCategoryRepository
{
    public async Task<Result> UpdateRangeAsync(IEnumerable<ContentSourceCategoryEntity> categories, CancellationToken cancellationToken = default)
    {
        foreach (var category in categories)
            await UpdateAsync(category, cancellationToken);
        return Result.Ok();
    }

    // The fake holds no model, so it accepts every closed category type.
    protected override RangeValidation Validate(
        IReadOnlyList<ContentSourceCategoryEntity> entities,
        UpsertRangeOptions options,
        CancellationToken cancellationToken) =>
        UpsertRangeValidator.Validate<ContentSourceCategoryEntity, Guid, (ContentSourceKey, string)>(
            entities, new FluentValidationAdapter<ContentSourceCategoryEntity>([new ContentSourceCategoryValidator()]),
            static row => (row.ContentSourceKey, row.ExternalKey), nameof(ContentSourceCategoryEntity.ExternalKey),
            static _ => null, options, cancellationToken);

    protected override bool HasSameKey(ContentSourceCategoryEntity stored, ContentSourceCategoryEntity proposed) =>
        stored.ContentSourceKey == proposed.ContentSourceKey && stored.ExternalKey == proposed.ExternalKey;

    protected override AppError? IdentityError(ContentSourceCategoryEntity stored, ContentSourceCategoryEntity proposed) =>
        stored.ContentSourceId == proposed.ContentSourceId
            ? null
            : ContentSourceCategoryErrors.SourceNotStored(proposed.ExternalKey, proposed.ContentSourceKey.Value);

    protected override ContentSourceCategoryEntity Copy(ContentSourceCategoryEntity proposed) => proposed with { };

    protected override ContentSourceCategoryEntity Merge(ContentSourceCategoryEntity stored, ContentSourceCategoryEntity proposed) =>
        stored with { Route = proposed.Route, CategorySetKey = proposed.CategorySetKey ?? stored.CategorySetKey };
}

/// <summary>Keeps publishers' texts in memory, as the store's replace does.</summary>
internal sealed class MemoryContentPublisherTextRepository : IContentPublisherTextRepository
{
    /// <summary>Gets the stored texts.</summary>
    public List<ContentPublisherTextModel> Rows { get; } = [];

    /// <inheritdoc />
    public Task<IReadOnlyList<ContentPublisherTextModel>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContentPublisherTextModel>>([.. Rows]);

    /// <inheritdoc />
    public Task ReplaceAsync(
        IReadOnlyCollection<Guid> contentPublisherIds,
        IReadOnlyCollection<ContentPublisherTextModel> texts,
        CancellationToken cancellationToken = default)
    {
        Rows.RemoveAll(row => contentPublisherIds.Contains(row.ContentPublisherId));
        Rows.AddRange(texts);

        return Task.CompletedTask;
    }
}
