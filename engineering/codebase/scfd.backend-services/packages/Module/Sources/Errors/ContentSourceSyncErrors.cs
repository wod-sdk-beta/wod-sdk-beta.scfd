using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;

/// <summary>Creates the errors of the content source sync.</summary>
internal static class ContentSourceSyncErrors
{
    /// <summary>Creates the error for a source whose publisher, platform or address differs from its row.</summary>
    /// <param name="key">The source's key.</param>
    /// <param name="fields">The names of the fields that differ.</param>
    /// <returns>The error.</returns>
    public static AppError ImmutableFieldsChanged(string key, IEnumerable<string> fields) =>
        AppErrorFactory.Conflict($"Content source {key} declares a new {string.Join(", ", fields)}; the stored row keeps its own.");

    /// <summary>Creates the error for a declared source whose publisher the store does not hold.</summary>
    /// <param name="key">The source's key.</param>
    /// <param name="publisherKey">The publisher's key.</param>
    /// <returns>The error.</returns>
    public static AppError PublisherNotStored(string key, string publisherKey) =>
        AppErrorFactory.Conflict($"Content source {key} names publisher {publisherKey}, which the store does not hold.");
}
