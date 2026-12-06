using System.Diagnostics.CodeAnalysis;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Represents a category tree: nodes keyed by English path, found by key or listed by parent.</summary>
/// <typeparam name="TNode">The node type, such as a source's own <see cref="SourceCategoryNode"/> or an
/// <see cref="InternalCategoryNode"/>.</typeparam>
/// <remarks>Only a load builds one, so every tree in hand is whole: each key has the <see cref="CategoryKey"/> form and
/// is unique, no node sits deeper than <see cref="MaxDepth"/>, and each parent exists. Lists keep the order the nodes
/// were loaded in.</remarks>
public class CategoryTree<TNode>
    where TNode : class, ICategoryNode
{
    /// <summary>Holds the deepest level a node may sit at.</summary>
    public const int MaxDepth = CategoryKey.MaxDepth;

    private readonly Dictionary<string, TNode> byKey;
    private readonly Dictionary<string, TNode[]> byParent;

    /// <summary>Initializes a tree from its nodes, after checking that they form one.</summary>
    /// <param name="nodes">The nodes, in any order; a parent may follow its children.</param>
    /// <exception cref="ArgumentException">A key is blank or has an empty segment, a key segment is not lowercase
    /// English kebab-case (<c>[a-z0-9]+(-[a-z0-9]+)*</c>), a key repeats, a node sits deeper than
    /// <see cref="MaxDepth"/>, or a node's parent is missing.</exception>
    protected CategoryTree(IEnumerable<TNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        var all = nodes.ToArray();
        byKey = new Dictionary<string, TNode>(StringComparer.Ordinal);

        foreach (var node in all)
        {
            ArgumentNullException.ThrowIfNull(node, nameof(nodes));

            if (node.Key is null || node.Key.Split('/').Any(string.IsNullOrWhiteSpace))
                throw Invalid($"The category key '{node.Key}' is blank or has an empty segment.");

            if (!CategoryKey.IsValid(node.Key))
                throw Invalid($"The category key '{node.Key}' is not lowercase English kebab-case segments.");

            if (!byKey.TryAdd(node.Key, node))
                throw Invalid($"The category key '{node.Key}' repeats.");

            var depth = CategoryKey.DepthOf(node.Key);

            if (depth > MaxDepth)
                throw Invalid($"The category '{node.Key}' sits at depth {depth}, deeper than {MaxDepth}.");
        }

        var orphan = all.FirstOrDefault(node => CategoryKey.ParentOf(node.Key) is { } parent && !byKey.ContainsKey(parent));

        if (orphan is not null)
        {
            throw Invalid(
                $"The category '{orphan.Key}' names the parent '{CategoryKey.ParentOf(orphan.Key)}', which the tree lacks.");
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

    /// <summary>Builds a tree from its nodes, after checking that they form one.</summary>
    /// <param name="nodes">The nodes, in any order; a parent may follow its children.</param>
    /// <returns>The tree, holding the nodes in the order given.</returns>
    /// <exception cref="ArgumentException">A key is blank or has an empty segment, a key segment is not lowercase
    /// English kebab-case, a key repeats, a node sits deeper than <see cref="MaxDepth"/>, or a node's parent is
    /// missing.</exception>
    public static CategoryTree<TNode> Load(IEnumerable<TNode> nodes)
    {
        return new CategoryTree<TNode>(nodes);
    }

    /// <summary>Creates the error a load raises on nodes that do not form a tree.</summary>
    /// <param name="message">What is wrong, naming the node.</param>
    /// <returns>The error, against the <c>nodes</c> argument.</returns>
    protected static ArgumentException Invalid(string message)
    {
        return new ArgumentException(message, "nodes");
    }
}
