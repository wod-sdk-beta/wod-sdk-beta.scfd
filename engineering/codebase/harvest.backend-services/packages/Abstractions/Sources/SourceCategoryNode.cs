namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Represents one category of a source's own category tree, such as OLX's apartments under real
/// estate.</summary>
/// <remarks>The key is the source's own path of codes, so the parent and the depth follow from it, and a node cannot
/// name a parent its key does not start with.</remarks>
public sealed record SourceCategoryNode
{
    /// <summary>Gets the source's own path of category codes, separated by <c>/</c>, such as
    /// <c>nedvizhimost/kvartiry</c>.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the source's own identifier of the category, which survives a rename of its code.</summary>
    public required string NativeId { get; init; }

    /// <summary>Gets the category's name per locale code, such as <c>uz</c> and <c>ru</c>, as the source shows
    /// it.</summary>
    public required IReadOnlyDictionary<string, string> Labels { get; init; }

    /// <summary>Gets the path of the category's listing page, relative to the tree's base URL, such as
    /// <c>/nedvizhimost/kvartiry/</c>.</summary>
    public required string Route { get; init; }

    /// <summary>Gets whether the source offers the category in its own picker; a hidden category still has a
    /// route.</summary>
    public required bool InPicker { get; init; }

    /// <summary>Gets the SCFD taxonomy node the category maps to, such as <c>real-estate/apartments</c>; null while it
    /// maps to none.</summary>
    public string? TaxonomyKey { get; init; }

    /// <summary>Gets the parent's key: the key without its last segment; null for a top category.</summary>
    public string? ParentKey
    {
        get
        {
            var separator = Key.LastIndexOf('/');

            return separator < 0 ? null : Key[..separator];
        }
    }

    /// <summary>Gets the category's level in the tree, 1 for a top category: the number of segments in its
    /// key.</summary>
    public int Depth
    {
        get
        {
            return Key.Count(character => character == '/') + 1;
        }
    }
}
