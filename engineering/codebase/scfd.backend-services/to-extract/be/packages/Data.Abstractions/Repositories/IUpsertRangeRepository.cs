using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Data.Abstractions;

/// <summary>Accesses rows by their unique key and upserts ranges of them.</summary>
/// <typeparam name="TEntity">The type of entity to persist.</typeparam>
/// <typeparam name="TStored">The stored entity type or its identifier type.</typeparam>
/// <remarks>Results in a caller-owned transaction remain provisional until the caller commits.</remarks>
public interface IUpsertRangeRepository<TEntity, TStored>
    where TEntity : class, IEntity
    where TStored : notnull
{
    /// <summary>Upserts the range and returns each successful item's action and stored value.</summary>
    /// <param name="entities">The proposed entities in their original order.</param>
    /// <param name="options">The validation and write policies for this operation.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>One result per input in order, or all known failures when the range fails.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A processing method is undefined.</exception>
    /// <exception cref="NotSupportedException">The repository does not support a requested method.</exception>
    Task<Result<
        IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
        IReadOnlyList<RangeWriteFailureModel>
    >> UpsertRangeAsync(
        IReadOnlyList<TEntity> entities,
        UpsertRangeOptions options = default,
        CancellationToken cancellationToken = default);
}
