using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Holds one source's category layers: its own tree, its internal tree and the map between them, and resolves
/// a <see cref="PostSourceCategoryRef"/> against them.</summary>
/// <remarks>A ref for another source is a caller's mistake, so every lookup throws on it rather than answering
/// no. The layers come from specs their validators passed.</remarks>
public sealed class PostSourceCategoryLayers
{
    /// <summary>Initializes a source's category layers.</summary>
    /// <param name="map">The map, which holds both trees; its external tree names the source every ref resolved here
    /// names.</param>
    public PostSourceCategoryLayers(CategoryMap map)
    {
        ArgumentNullException.ThrowIfNull(map);

        Map = map;
    }

    /// <summary>Gets the post source's key, such as <c>olx_uz_website</c>.</summary>
    public string Source
    {
        get
        {
            return Map.External.PostSourceKey;
        }
    }

    /// <summary>Gets the source's own tree.</summary>
    public ExternalCategoryTree External
    {
        get
        {
            return Map.External;
        }
    }

    /// <summary>Gets the source's internal tree.</summary>
    public CategoryTree<InternalCategorySpec> Internal
    {
        get
        {
            return Map.Internal;
        }
    }

    /// <summary>Gets the map between the two trees.</summary>
    public CategoryMap Map { get; }

    /// <summary>Checks whether the ref's layer has the ref's key.</summary>
    /// <param name="category">A ref for this source.</param>
    /// <returns>Whether the tree the ref names has its key.</returns>
    /// <exception cref="ArgumentException">The ref names another source.</exception>
    public bool HasMatch(PostSourceCategoryRef category)
    {
        return Find(category) is not null;
    }

    /// <summary>Finds the node a ref points at.</summary>
    /// <param name="category">A ref for this source.</param>
    /// <returns>The node: a <see cref="ExternalCategorySpec"/> for an external ref, an
    /// <see cref="InternalCategorySpec"/> for an internal one.</returns>
    /// <exception cref="ArgumentException">The ref names another source, or its tree lacks its key.</exception>
    public ICategoryNode Resolve(PostSourceCategoryRef category)
    {
        return Find(category)
            ?? throw new ArgumentException(
                $"The {category.LayerType.ToString().ToLowerInvariant()} tree of '{Source}' lacks the category '{category.Key}'.",
                nameof(category));
    }

    private ICategoryNode? Find(PostSourceCategoryRef category)
    {
        ArgumentNullException.ThrowIfNull(category);

        if (!string.Equals(category.Source, Source, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"The category ref '{category}' names the source '{category.Source}', not '{Source}'.", nameof(category));
        }

        if (category.LayerType == CategoryLayerType.External)
            return External.TryFind(category.Key, out var external) ? external : null;

        return Internal.TryFind(category.Key, out var internalNode) ? internalNode : null;
    }
}
