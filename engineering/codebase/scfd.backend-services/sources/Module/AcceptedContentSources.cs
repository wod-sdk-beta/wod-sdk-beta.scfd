using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module;

/// <summary>Finds the stored source a setup provisions against, by key, among the sources this host accepted.</summary>
internal static class AcceptedContentSources
{
    /// <summary>Finds a stored source by key and requires this host's sync to have accepted it.</summary>
    /// <param name="stored">The stored sources.</param>
    /// <param name="key">The key of the spec the setup provisions.</param>
    /// <param name="eligible">The sources this host's last sync accepted.</param>
    /// <returns>The source, or a <c>Conflict</c> naming the key when it is not stored or its package is not loaded.</returns>
    internal static Result<ContentSourceModel> Find(IEnumerable<ContentSourceModel> stored, ContentSourceKey key, EligibleContentSources eligible) =>
        stored.FirstOrDefault(item => item.Key == key.Value) is { } source && eligible.Contains(source.Id)
            ? Result<ContentSourceModel>.Ok(source)
            : Result<ContentSourceModel>.Fail(AppErrorFactory.Conflict(
                $"The content source '{key.Value}' is not available: its package is not loaded on this host."));
}
