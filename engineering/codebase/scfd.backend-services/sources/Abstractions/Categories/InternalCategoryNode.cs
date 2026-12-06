namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Represents one category of a source's internal tree: the curated set a product picks from, each node
/// merging whole subtrees of the source's own tree, such as apartments merging OLX's apartments.</summary>
/// <remarks>A <see cref="SourceCategoryMap"/> checks the merges against the source's own tree: each names a known node,
/// and no external node is covered twice.</remarks>
public sealed record InternalCategoryNode : ICategoryNode
{
    /// <inheritdoc />
    public required string Key { get; init; }

    /// <inheritdoc />
    public required IReadOnlyDictionary<string, string> Labels { get; init; }

    /// <summary>Gets the keys of the source's own categories this node merges, each taken with its whole subtree; empty
    /// for a node that only groups its internal children.</summary>
    public IReadOnlyList<string> Merges { get; init; } = [];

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
