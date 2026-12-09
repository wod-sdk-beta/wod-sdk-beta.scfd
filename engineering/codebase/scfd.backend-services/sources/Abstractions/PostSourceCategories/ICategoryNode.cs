namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Defines the data of a category tree node.</summary>
/// <remarks>The parent and the depth follow from the key (<see cref="CategoryKey"/>), so a node cannot name a parent
/// its key does not start with.</remarks>
public interface ICategoryNode
{
    /// <summary>Gets the category's English path.</summary>
    string Key { get; }

    /// <summary>Gets the category's name per locale code, such as <c>uz</c> and <c>ru</c>.</summary>
    IReadOnlyDictionary<string, string> Labels { get; }

    /// <summary>Gets the parent's key: the key without its last segment; null for a top category.</summary>
    string? ParentKey { get; }

    /// <summary>Gets the category's level in the tree, 1 for a top category: the number of segments in its
    /// key.</summary>
    int Depth { get; }
}
