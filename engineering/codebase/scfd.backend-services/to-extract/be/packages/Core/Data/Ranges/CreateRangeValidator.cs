using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Data.Ranges;

/// <summary>Validates the complete set of rows a range create proposes, before any of them is written.</summary>
public static class CreateRangeValidator
{
    /// <summary>Validates that no row is missing and no ID repeats, then each row by the caller's check.</summary>
    /// <typeparam name="TEntity">The range's entity.</typeparam>
    /// <typeparam name="TId">The entity's identifier.</typeparam>
    /// <param name="entities">The proposed rows in input order.</param>
    /// <param name="rowErrorOf">Selects the error only the caller knows about a row, or null.</param>
    /// <returns>The error of the first refused row in input order, or null when every row passes.</returns>
    public static ValidationError? Validate<TEntity, TId>(
        IReadOnlyList<TEntity> entities,
        Func<TEntity, ValidationError?> rowErrorOf)
        where TEntity : class, IEntityWithId<TId>
        where TId : notnull, IEquatable<TId>
    {
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(rowErrorOf);

        var repeated = entities.Index().Where(static item => item.Item is not null)
            .Select(static item => (item.Index, item.Item.Id)).RepeatedIndices();
        for (var index = 0; index < entities.Count; index++)
        {
            if (entities[index] is not { } row)
                return ValidationError.From([RangeFieldErrors.MissingItem]);
            if (repeated.Contains(index))
                return ValidationError.From([RangeFieldErrors.DuplicateId]);
            if (rowErrorOf(row) is { } error)
                return error;
        }

        return null;
    }
}
