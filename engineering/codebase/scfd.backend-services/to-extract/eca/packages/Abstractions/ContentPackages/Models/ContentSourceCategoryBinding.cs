using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;

/// <summary>Represents a content source's binding to the external category enum its category rows hold.</summary>
public sealed record ContentSourceCategoryBinding
{
    /// <summary>Gets the key of the source whose categories the enum lists.</summary>
    public required ContentSourceKey ContentSourceKey { get; init; }

    /// <summary>Gets the source's external category enum type.</summary>
    public required Type ExternalCategoryType { get; init; }

    /// <summary>Gets the name the declaration gives the enum's categories, stored with every category row.</summary>
    /// <remarks>A snake_case key that outlives a rename of the enum; a source that stored another one is refused.</remarks>
    public required string CategorySetKey { get; init; }

    /// <summary>Binds a source to its external category enum.</summary>
    /// <typeparam name="TExternal">The source's external category enum.</typeparam>
    /// <param name="contentSourceKey">The key of the source.</param>
    /// <param name="categorySetKey">The declaration's name for the enum's categories.</param>
    /// <returns>The binding.</returns>
    public static ContentSourceCategoryBinding Of<TExternal>(ContentSourceKey contentSourceKey, string categorySetKey)
        where TExternal : struct, Enum
    {
        return new() { ContentSourceKey = contentSourceKey, ExternalCategoryType = typeof(TExternal), CategorySetKey = categorySetKey };
    }
}
