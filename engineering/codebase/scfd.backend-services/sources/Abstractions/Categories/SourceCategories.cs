namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Holds one source's category layers: its own tree, its internal tree and the map between them, and resolves
/// a <see cref="SourceCategoryRef"/> against them.</summary>
/// <remarks>A ref for another source is a caller's mistake, so every lookup throws on it rather than answering
/// no.</remarks>
public sealed class SourceCategories
{
    /// <summary>Initializes a source's category layers.</summary>
    /// <param name="source">The source's key, such as <c>olx-uz</c>; every ref resolved here names it.</param>
    /// <param name="map">The map, which holds both trees.</param>
    /// <exception cref="ArgumentException">The source is blank.</exception>
    public SourceCategories(string source, SourceCategoryMap map)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(map);

        Source = source;
        Map = map;
    }

    /// <summary>Gets the source's key, such as <c>olx-uz</c>.</summary>
    public string Source { get; }

    /// <summary>Gets the source's own tree.</summary>
    public SourceCategoryTree External
    {
        get
        {
            return Map.External;
        }
    }

    /// <summary>Gets the source's internal tree.</summary>
    public CategoryTree<InternalCategoryNode> Internal
    {
        get
        {
            return Map.Internal;
        }
    }

    /// <summary>Gets the map between the two trees.</summary>
    public SourceCategoryMap Map { get; }

    /// <summary>Checks whether the ref's layer has the ref's key.</summary>
    /// <param name="category">A ref for this source.</param>
    /// <returns>Whether the tree the ref names has its key.</returns>
    /// <exception cref="ArgumentException">The ref names another source.</exception>
    public bool HasMatch(SourceCategoryRef category)
    {
        return Find(category) is not null;
    }

    /// <summary>Finds the node a ref points at.</summary>
    /// <param name="category">A ref for this source.</param>
    /// <returns>The node: a <see cref="SourceCategoryNode"/> for an external ref, an
    /// <see cref="InternalCategoryNode"/> for an internal one.</returns>
    /// <exception cref="ArgumentException">The ref names another source, or its tree lacks its key.</exception>
    public ICategoryNode Resolve(SourceCategoryRef category)
    {
        return Find(category)
            ?? throw new ArgumentException(
                $"The {category.Layer.ToString().ToLowerInvariant()} tree of '{Source}' lacks the category '{category.Key}'.",
                nameof(category));
    }

    private ICategoryNode? Find(SourceCategoryRef category)
    {
        ArgumentNullException.ThrowIfNull(category);

        if (!string.Equals(category.Source, Source, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"The category ref '{category}' names the source '{category.Source}', not '{Source}'.", nameof(category));
        }

        if (category.Layer == CategoryLayer.External)
            return External.TryFind(category.Key, out var external) ? external : null;

        return Internal.TryFind(category.Key, out var internalNode) ? internalNode : null;
    }
}
