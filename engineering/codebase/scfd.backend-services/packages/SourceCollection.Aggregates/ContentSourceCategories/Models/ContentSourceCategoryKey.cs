using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;

/// <summary>Represents the unique key of a content source category.</summary>
/// <param name="ContentSourceKey">The key of the category's source.</param>
/// <param name="ExternalKey">The external member's name within that source.</param>
internal readonly record struct ContentSourceCategoryKey(ContentSourceKey ContentSourceKey, string ExternalKey)
{
    /// <summary>Gets the key as its text, which is blank while the source key is.</summary>
    /// <returns>The key's text.</returns>
    public override string ToString()
    {
        return string.IsNullOrWhiteSpace(ContentSourceKey.Value) ? string.Empty : $"({ContentSourceKey}, {ExternalKey})";
    }
}
