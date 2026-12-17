using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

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
        Property = nameof(ContentPublisherEntity.Id), Code = "DuplicateId", Message = "Supply each row ID once.",
    };

    /// <summary>Validates publisher rows and their organization keys.</summary>
    /// <param name="entities">The publishers in input order.</param>
    /// <param name="validator">The publisher validator.</param>
    /// <param name="options">The policies for this range.</param>
    /// <param name="cancellationToken">Cancels validation.</param>
    /// <returns>Eligible indices and validation failures in original input order.</returns>
    public static RangeValidation Validate(
        IReadOnlyList<ContentPublisherEntity> entities,
        IValidator<ContentPublisherEntity> validator,
        UpsertRangeOptions options = default, CancellationToken cancellationToken = default) =>
        ValidateRange(entities, validator, static _ => true, static row => (row.Key.Value, null),
            nameof(ContentPublisherEntity.Key), options, cancellationToken);

    /// <summary>Validates source rows and their source keys.</summary>
    /// <param name="entities">The sources in input order.</param>
    /// <param name="validator">The source validator.</param>
    /// <param name="options">The policies for this range.</param>
    /// <param name="cancellationToken">Cancels validation.</param>
    /// <returns>Eligible indices and validation failures in original input order.</returns>
    public static RangeValidation Validate(
        IReadOnlyList<ContentSourceEntity> entities,
        IValidator<ContentSourceEntity> validator,
        UpsertRangeOptions options = default, CancellationToken cancellationToken = default) =>
        ValidateRange(entities, validator, static _ => true, static row => (row.Key.Value, null),
            nameof(ContentSourceEntity.Key), options, cancellationToken);

    /// <summary>Validates category rows, their registered types and external member keys within each source.</summary>
    /// <param name="entities">The categories in input order.</param>
    /// <param name="validator">The category validator.</param>
    /// <param name="maps">Tells whether a row's closed CLR type is the one registered for its source key.</param>
    /// <param name="options">The policies for this range.</param>
    /// <param name="cancellationToken">Cancels validation.</param>
    /// <returns>Eligible indices and validation failures in original input order.</returns>
    public static RangeValidation Validate(
        IReadOnlyList<ContentSourceCategoryEntity> entities,
        IValidator<ContentSourceCategoryEntity> validator,
        Func<ContentSourceCategoryEntity, bool> maps,
        UpsertRangeOptions options = default, CancellationToken cancellationToken = default) =>
        ValidateRange(entities, validator, maps, static row => (row.ContentSourceKey.Value, row.ExternalKey),
            nameof(ContentSourceCategoryEntity.ExternalKey), options, cancellationToken);

    private static RangeValidation ValidateRange<TEntity>(
        IReadOnlyList<TEntity> entities, IValidator<TEntity> validator, Func<TEntity, bool> maps,
        Func<TEntity, (string Key, string? ExternalKey)> keyOf, string keyProperty, UpsertRangeOptions options,
        CancellationToken cancellationToken) where TEntity : class, IEntityWithId<Guid>
    {
        if (!Enum.IsDefined(options.ValidationProcessingMethod) || !Enum.IsDefined(options.WriteProcessingMethod))
            throw new ArgumentOutOfRangeException(nameof(options));
        if (options.WriteProcessingMethod == RangeProcessingMethod.PerItem)
            throw new NotSupportedException("Content upserts require an atomic database write.");

        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(validator);
        ArgumentNullException.ThrowIfNull(maps);
        cancellationToken.ThrowIfCancellationRequested();

        var checks = new (ValidationError? Error, bool RepeatedId, bool RepeatedKey)[entities.Count];
        Dictionary<Guid, int> firstById = [];
        Dictionary<(string Key, string? ExternalKey), int> firstByKey = [];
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
            if (!string.IsNullOrWhiteSpace(key.Key) && !firstByKey.TryAdd(key, index))
                checks[firstByKey[key]].RepeatedKey = checks[index].RepeatedKey = true;
        }

        var duplicateKey = new FieldError
        {
            Property = keyProperty, Code = "DuplicateKey", Message = "Supply each content upsert key once.",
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

    private static ValidationError Append(ValidationError? error, FieldError failure) =>
        error is null ? ValidationError.From([failure]) : error with { Failures = [.. error.Failures, failure] };
}
