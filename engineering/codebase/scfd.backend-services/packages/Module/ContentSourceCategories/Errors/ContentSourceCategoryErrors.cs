using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;

/// <summary>Creates the errors of content source category range writes.</summary>
internal static class ContentSourceCategoryErrors
{
    /// <summary>Creates the field error for a category whose type is not registered for its source key.</summary>
    /// <returns>The error.</returns>
    public static FieldError UnmappedCategory()
    {
        return new FieldError
        {
            Property = nameof(ContentSourceCategoryEntity.ContentSourceKey), Code = "UnmappedCategory",
            Message = "Supply a category whose type is registered for its source key.",
        };
    }

    /// <summary>Creates the error for a category whose source id and key name no stored source together.</summary>
    /// <param name="externalKey">The category's external member.</param>
    /// <param name="contentSourceKey">The key of the category's source.</param>
    /// <returns>The error.</returns>
    public static AppError SourceNotStored(string externalKey, string contentSourceKey)
    {
        return AppErrorFactory.Conflict(
            $"Category {externalKey} names content source {contentSourceKey} by an id that is not stored for it.");
    }

    /// <summary>Creates the error for a source whose stored categories belong to another category set.</summary>
    /// <param name="contentSourceKey">The key of the category's source.</param>
    /// <param name="storedSetKey">The set the source's rows belong to.</param>
    /// <param name="declaredSetKey">The set the write declares.</param>
    /// <returns>The error.</returns>
    public static AppError CategorySetChanged(
        string contentSourceKey,
        string storedSetKey,
        string declaredSetKey)
    {
        return ValidationError.From(
        [
            new FieldError
            {
                Property = "CategorySetKey",
                Code = "CategorySetChanged",
                Message = $"Content source {contentSourceKey} stores the categories of set {storedSetKey}, not {declaredSetKey}."
                    + " Stored member names would change their meaning; keep the set key the source was given.",
            },
        ]);
    }

    /// <summary>Creates the error for a bound source the source range did not accept.</summary>
    /// <param name="contentSourceKey">The key of the bound source.</param>
    /// <returns>The error.</returns>
    public static AppError BindingSourceNotStored(string contentSourceKey)
    {
        return AppErrorFactory.Conflict($"The category binding of content source {contentSourceKey} names no accepted source.");
    }

    /// <summary>Creates the error for a range whose source changed during the write.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeSourceNotStored()
    {
        return AppErrorFactory.Conflict("A category of the range names a content source the store does not hold.");
    }

    /// <summary>Creates the error for final routes that two members of one source share.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeRouteTaken()
    {
        return AppErrorFactory.Conflict("Two categories of one content source hold the same route at commit.");
    }
}
