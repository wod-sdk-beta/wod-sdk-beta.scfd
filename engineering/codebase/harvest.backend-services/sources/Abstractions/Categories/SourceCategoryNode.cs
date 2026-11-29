namespace WoW.Two.Sdk.Beta.Be.Sources.Categories;

/// <summary>Represents one category of a source's own category tree, such as OLX's apartments under real
/// estate.</summary>
/// <remarks>The key is SCFD's English path, so the parent and the depth follow from it, and a node cannot name a parent
/// its key does not start with. The source's own codes stay in <see cref="Route"/> and <see cref="NativeId"/>.</remarks>
public sealed record SourceCategoryNode
{
    /// <summary>Gets the category's English path: lowercase kebab-case segments separated by <c>/</c>, such as
    /// <c>real-estate/apartments</c>.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the source's own identifier of the category, which survives a rename of its route.</summary>
    public required string NativeId { get; init; }

    /// <summary>Gets the category's name per locale code, such as <c>uz</c> and <c>ru</c>, as the source shows
    /// it.</summary>
    public required IReadOnlyDictionary<string, string> Labels { get; init; }

    /// <summary>Gets the path of the category's listing page in the source's own codes, relative to the tree's base URL,
    /// such as <c>/nedvizhimost/kvartiry/</c>; stored per node, since it does not follow from the key.</summary>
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
