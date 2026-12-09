namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

/// <summary>Represents the declaration specification of one category in a source's curated internal tree.</summary>
public sealed record InternalCategorySpec : ICategoryNode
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
