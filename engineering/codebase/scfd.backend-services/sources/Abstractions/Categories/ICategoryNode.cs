namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Represents one node of a category tree, keyed by its English path.</summary>
/// <remarks>The parent and the depth follow from the key (<see cref="CategoryKey"/>), so a node cannot name a parent
/// its key does not start with.</remarks>
public interface ICategoryNode
{
    /// <summary>Gets the category's English path: lowercase kebab-case segments separated by <c>/</c>, such as
    /// <c>real-estate/apartments</c>.</summary>
    string Key { get; }

    /// <summary>Gets the category's name per locale code, such as <c>uz</c> and <c>ru</c>.</summary>
    IReadOnlyDictionary<string, string> Labels { get; }

    /// <summary>Gets the parent's key: the key without its last segment; null for a top category.</summary>
    string? ParentKey { get; }

    /// <summary>Gets the category's level in the tree, 1 for a top category: the number of segments in its
    /// key.</summary>
    int Depth { get; }
}
