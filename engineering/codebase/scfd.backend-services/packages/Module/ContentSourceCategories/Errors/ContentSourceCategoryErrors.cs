using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;

/// <summary>Creates the errors of content source category range writes.</summary>
internal static class ContentSourceCategoryErrors
{
    /// <summary>Creates the error for a category whose source id and key name no stored source together.</summary>
    /// <param name="externalKey">The category's external member.</param>
    /// <param name="contentSourceKey">The key of the category's source.</param>
    /// <returns>The error.</returns>
    public static AppError SourceNotStored(string externalKey, string contentSourceKey) =>
        AppErrorFactory.Conflict(
            $"Category {externalKey} names content source {contentSourceKey} by an id that is not stored for it.");

    /// <summary>Creates the error for a bound source the source range did not accept.</summary>
    /// <param name="contentSourceKey">The key of the bound source.</param>
    /// <returns>The error.</returns>
    public static AppError BindingSourceNotStored(string contentSourceKey) =>
        AppErrorFactory.Conflict($"The category binding of content source {contentSourceKey} names no accepted source.");

    /// <summary>Creates the error for a range whose source changed during the write.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeSourceNotStored() =>
        AppErrorFactory.Conflict("A category of the range names a content source the store does not hold.");

    /// <summary>Creates the error for final routes that two members of one source share.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeRouteTaken() =>
        AppErrorFactory.Conflict("Two categories of one content source hold the same route at commit.");
}
