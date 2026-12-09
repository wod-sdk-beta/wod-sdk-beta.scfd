using System.Diagnostics.CodeAnalysis;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Represents a category tree: nodes keyed by English path, found by key or listed by parent.</summary>
/// <typeparam name="TNode">The node type, such as a source's own <see cref="ExternalCategorySpec"/> or an
/// <see cref="InternalCategorySpec"/>.</typeparam>
/// <remarks>
/// - The tree orders its nodes as loaded.
/// - Category keys follow <see cref="Constants.CategoryConstants.KeyPattern"/>.
/// - The tree expects nodes the validator of their spec passed, and checks none of the key form, the depth, the repeats
///   or the parents.
/// </remarks>
public class CategoryTree<TNode>
    where TNode : class, ICategoryNode
{
    private readonly Dictionary<string, TNode> byKey;
    private readonly Dictionary<string, TNode[]> byParent;

    /// <summary>Initializes a tree from its nodes.</summary>
    /// <param name="nodes">The nodes, in any order; a parent may follow its children.</param>
    protected CategoryTree(IEnumerable<TNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        var all = nodes.ToArray();
        byKey = new Dictionary<string, TNode>(StringComparer.Ordinal);

        foreach (var node in all)
        {
            ArgumentNullException.ThrowIfNull(node, nameof(nodes));

            byKey.TryAdd(node.Key, node);
        }

        Nodes = all;
        Top = all.Where(node => CategoryKey.ParentOf(node.Key) is null).ToArray();
        byParent = all
            .Where(node => CategoryKey.ParentOf(node.Key) is not null)
            .GroupBy(node => CategoryKey.ParentOf(node.Key)!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
    }

    /// <summary>Gets every node, in load order.</summary>
    public IReadOnlyList<TNode> Nodes { get; }

    /// <summary>Gets the top categories, the nodes at depth 1, in load order.</summary>
    public IReadOnlyList<TNode> Top { get; }

    /// <summary>Lists a node's children, in load order.</summary>
    /// <param name="key">The parent's key.</param>
    /// <returns>The children; empty for a leaf or a key the tree lacks.</returns>
    public IReadOnlyList<TNode> ChildrenOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        return byParent.TryGetValue(key, out var children) ? children : [];
    }

    /// <summary>Finds a node by its key.</summary>
    /// <param name="key">The node's key, such as <c>real-estate/apartments</c>.</param>
    /// <param name="node">The node, when the tree has it.</param>
    /// <returns>Whether the tree has the key.</returns>
    public bool TryFind(string key, [NotNullWhen(true)] out TNode? node)
    {
        ArgumentNullException.ThrowIfNull(key);

        return byKey.TryGetValue(key, out node);
    }

    /// <summary>Builds a tree from its nodes.</summary>
    /// <param name="nodes">The nodes, in any order; a parent may follow its children. The nodes' spec must have passed
    /// its validator.</param>
    /// <returns>The tree, holding the nodes in the order given.</returns>
    public static CategoryTree<TNode> Load(IEnumerable<TNode> nodes)
    {
        return new CategoryTree<TNode>(nodes);
    }
}
