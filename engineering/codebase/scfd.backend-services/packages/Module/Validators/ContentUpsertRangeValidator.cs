using System.Runtime.CompilerServices;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Validators;

using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);

/// <summary>Validates the complete set of proposed content upserts before filtering or grouping.</summary>
/// <remarks>Indices refer to the original input. The store checks persisted identities and constraints.</remarks>
internal static class ContentUpsertRangeValidator
{
    private static readonly FieldError MissingItem = new()
    {
        Property = string.Empty, Code = "MissingItem", Message = "Supply a content row.",
    };

    private static readonly FieldError UnmappedCategory = new()
    {
        Property = nameof(ContentSourceCategoryEntity.ContentSourceKey), Code = "UnmappedCategory",
        Message = "Supply a category whose type is registered for its source key.",
    };

    private static readonly FieldError DuplicateId = new()
    {
        Property = nameof(IEntityWithId<Guid>.Id), Code = "DuplicateId", Message = "Supply each row ID once.",
    };

    /// <summary>Validates a range's rows, their type mapping and the uniqueness of their IDs and keys.</summary>
    /// <typeparam name="TEntity">The range's entity.</typeparam>
    /// <typeparam name="TKey">The key a stored row is matched by; a composite one leads with its owner's key.</typeparam>
    /// <param name="entities">The proposed rows in input order.</param>
    /// <param name="validator">The row validator.</param>
    /// <param name="keyOf">Selects a row's key.</param>
    /// <param name="keyPropertyName">The property a repeated key is reported under.</param>
    /// <param name="maps">Tells whether the host maps a row's type.</param>
    /// <param name="options">The policies for this range.</param>
    /// <param name="cancellationToken">Cancels validation.</param>
    /// <returns>Eligible indices and validation failures in original input order.</returns>
    public static RangeValidation Validate<TEntity, TKey>(
        IReadOnlyList<TEntity> entities, IValidator<TEntity> validator, Func<TEntity, TKey> keyOf, string keyPropertyName,
        Func<TEntity, bool> maps, UpsertRangeOptions options = default, CancellationToken cancellationToken = default)
        where TEntity : class, IEntityWithId<Guid>
        where TKey : notnull
    {
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(keyOf);
        ArgumentNullException.ThrowIfNull(keyPropertyName);
        ArgumentNullException.ThrowIfNull(maps);
        cancellationToken.ThrowIfCancellationRequested();

        var checks = new (ValidationError? Error, bool RepeatedId, bool RepeatedKey)[entities.Count];
        Dictionary<Guid, int> firstById = [];
        Dictionary<TKey, int> firstByKey = [];
        for (var index = 0; index < checks.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entities[index] is not { } row)
            {
                checks[index].Error = ValidationError.From([MissingItem]);
                continue;
            }

            // An unmapped row still joins the duplicate groups below, so its errors merge into one diagnostic.
            var error = validator.Validate(row);
            checks[index].Error = maps(row) ? error : Append(error, UnmappedCategory);
            // An invalid row still conflicts with every other occurrence of its ID or key.
            if (row.Id != Guid.Empty && !firstById.TryAdd(row.Id, index))
                checks[firstById[row.Id]].RepeatedId = checks[index].RepeatedId = true;
            var key = keyOf(row);
            if (!IsBlank(key) && !firstByKey.TryAdd(key, index))
                checks[firstByKey[key]].RepeatedKey = checks[index].RepeatedKey = true;
        }

        var duplicateKey = new FieldError
        {
            Property = keyPropertyName, Code = "DuplicateKey", Message = "Supply each content upsert key once.",
        };
        List<int> validIndices = [];
        List<IndexedRangeWriteFailureModel> failures = [];
        for (var index = 0; index < checks.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (error, repeatedId, repeatedKey) = checks[index];
            if (repeatedId)
                error = Append(error, DuplicateId);
            if (repeatedKey)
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
