using System.Runtime.CompilerServices;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Data.Ranges;

using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);

/// <summary>Validates the complete set of proposed upserts before filtering or grouping.</summary>
/// <remarks>Indices refer to the original input. The store checks persisted identities and constraints.</remarks>
public static class UpsertRangeValidator
{
    private static readonly FieldError MissingItem = new()
    {
        Property = string.Empty, Code = "MissingItem", Message = "Supply a row.",
    };

    private static readonly FieldError DuplicateId = new()
    {
        Property = nameof(IEntityWithId<Guid>.Id), Code = "DuplicateId", Message = "Supply each row ID once.",
    };

    /// <summary>Validates a range's rows and the uniqueness of their IDs and keys.</summary>
    /// <typeparam name="TEntity">The range's entity.</typeparam>
    /// <typeparam name="TId">The entity's identifier.</typeparam>
    /// <typeparam name="TKey">The key matching a stored row; a composite one leads with its owner's key.</typeparam>
    /// <param name="entities">The proposed rows in input order.</param>
    /// <param name="validator">The row validator.</param>
    /// <param name="keyOf">Selects a row's key.</param>
    /// <param name="keyPropertyName">The property a repeated key is reported under.</param>
    /// <param name="rowErrorOf">Selects the error only the caller knows about a row, or null.</param>
    /// <param name="options">The policies for this range.</param>
    /// <param name="cancellationToken">Cancels validation.</param>
    /// <returns>Eligible indices and validation failures in original input order.</returns>
    public static RangeValidation Validate<TEntity, TId, TKey>(
        IReadOnlyList<TEntity> entities,
        IValidator<TEntity> validator,
        Func<TEntity, TKey> keyOf,
        string keyPropertyName,
        Func<TEntity, FieldError?> rowErrorOf,
        UpsertRangeOptions options = default,
        CancellationToken cancellationToken = default)
        where TEntity : class, IEntityWithId<TId>
        where TId : notnull, IEquatable<TId>
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(keyOf);
        ArgumentNullException.ThrowIfNull(keyPropertyName);
        ArgumentNullException.ThrowIfNull(rowErrorOf);
        cancellationToken.ThrowIfCancellationRequested();

        var errors = new ValidationError?[entities.Count];
        List<(int Index, TId Id)> ids = [];
        List<(int Index, TKey Key)> keys = [];
        for (var index = 0; index < errors.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entities[index] is not { } row)
            {
                errors[index] = ValidationError.From([MissingItem]);
                continue;
            }

            // A refused row still joins the duplicate groups below, so its errors merge into one diagnostic.
            var error = validator.Validate(row);
            errors[index] = rowErrorOf(row) is { } rowError ? Append(error, rowError) : error;
            if (!EqualityComparer<TId>.Default.Equals(row.Id, default))
                ids.Add((index, row.Id));
            var key = keyOf(row);
            if (!IsBlank(key))
                keys.Add((index, key));
        }

        var repeatedIds = ids.RepeatedIndices();
        var repeatedKeys = keys.RepeatedIndices();
        var duplicateKey = new FieldError
        {
            Property = keyPropertyName, Code = "DuplicateKey", Message = "Supply each key once.",
        };
        List<int> validIndices = [];
        List<IndexedRangeWriteFailureModel> failures = [];
        for (var index = 0; index < errors.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var error = errors[index];
            if (repeatedIds.Contains(index))
                error = Append(error, DuplicateId);
            if (repeatedKeys.Contains(index))
                error = Append(error, duplicateKey);
            if (error is null)
                validIndices.Add(index);
            else
                failures.Add(RangeWriteFailureModel.Validation(index, error));
        }

        if (options.ValidationProcessingMethod == RangeProcessingMethod.Atomic && failures.Count > 0)
            validIndices.Clear();
        return (validIndices.AsReadOnly(), failures.AsReadOnly());
    }

    // A key without text is never a duplicate; a composite key's text is its leading part's.
    private static bool IsBlank<TKey>(TKey key) =>
        string.IsNullOrWhiteSpace((key is ITuple { Length: > 0 } parts ? parts[0] : key)?.ToString());

    private static ValidationError Append(ValidationError? error, FieldError failure) =>
        error is null ? ValidationError.From([failure]) : error with { Failures = [.. error.Failures, failure] };
}
