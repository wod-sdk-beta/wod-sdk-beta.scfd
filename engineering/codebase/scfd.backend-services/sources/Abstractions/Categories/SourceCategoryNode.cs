namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Represents one category of a source's own category tree (the external layer), such as OLX's apartments
/// under real estate.</summary>
/// <remarks>The key is our English path, so the parent and the depth follow from it. The source's own codes stay in
/// <see cref="Route"/> and <see cref="NativeId"/>.</remarks>
public sealed record SourceCategoryNode : ICategoryNode
{
    /// <inheritdoc />
    public required string Key { get; init; }

    /// <summary>Gets the source's own identifier of the category, which survives a rename of its route.</summary>
    public required string NativeId { get; init; }

    /// <inheritdoc />
    public required IReadOnlyDictionary<string, string> Labels { get; init; }

    /// <summary>Gets the path of the category's listing page in the source's own codes, relative to the tree's base URL,
    /// such as <c>/nedvizhimost/kvartiry/</c>; stored per node, since it does not follow from the key.</summary>
    public required string Route { get; init; }

    /// <summary>Gets whether the source offers the category in its own picker; a hidden category still has a
    /// route.</summary>
    public required bool IsInPicker { get; init; }

    /// <inheritdoc />
    public string? ParentKey
    {
        get
        {
            return CategoryKey.ParentOf(Key);
        }
    }

    /// <inheritdoc />
    public int Depth
    {
        get
        {
            return CategoryKey.DepthOf(Key);
        }
    }
}
