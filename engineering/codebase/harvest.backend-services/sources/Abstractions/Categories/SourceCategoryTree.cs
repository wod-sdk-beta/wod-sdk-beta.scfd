using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace WoW.Two.Sdk.Beta.Be.Sources.Categories;

/// <summary>Represents a source's own category tree: its base URL and its nodes, found by key or listed by
/// parent.</summary>
/// <remarks>Only <see cref="Load"/> builds one, so every tree in hand is whole: each parent exists, and keys and native
/// ids are unique. Lists keep the order the nodes were loaded in.</remarks>
public sealed partial class SourceCategoryTree
{
    /// <summary>Holds the deepest level a node may sit at.</summary>
    public const int MaxDepth = 6;

    private readonly Dictionary<string, SourceCategoryNode> byKey;
    private readonly Dictionary<string, SourceCategoryNode[]> byParent;

    private SourceCategoryTree(Uri baseUrl, SourceCategoryNode[] nodes)
    {
        BaseUrl = baseUrl;
        Nodes = nodes;
        Top = nodes.Where(node => node.ParentKey is null).ToArray();
        byKey = nodes.ToDictionary(node => node.Key, StringComparer.Ordinal);
        byParent = nodes
            .Where(node => node.ParentKey is not null)
            .GroupBy(node => node.ParentKey!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
    }

    /// <summary>Gets the absolute URL every node's route is relative to, such as <c>https://www.olx.uz/</c>.</summary>
    public Uri BaseUrl { get; }

    /// <summary>Gets every node, in load order.</summary>
    public IReadOnlyList<SourceCategoryNode> Nodes { get; }

    /// <summary>Gets the top categories, the nodes at depth 1, in load order.</summary>
    public IReadOnlyList<SourceCategoryNode> Top { get; }

    /// <summary>Lists a node's children, in load order.</summary>
    /// <param name="key">The parent's key.</param>
    /// <returns>The children; empty for a leaf or a key the tree lacks.</returns>
    public IReadOnlyList<SourceCategoryNode> ChildrenOf(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        return byParent.TryGetValue(key, out var children) ? children : [];
    }

    /// <summary>Finds a node by its key.</summary>
    /// <param name="key">The node's key, such as <c>real-estate/apartments</c>.</param>
    /// <param name="node">The node, when the tree has it.</param>
    /// <returns>Whether the tree has the key.</returns>
    public bool TryFind(string key, [NotNullWhen(true)] out SourceCategoryNode? node)
    {
        ArgumentNullException.ThrowIfNull(key);

        return byKey.TryGetValue(key, out node);
    }

    /// <summary>Builds a tree from its nodes, after checking that they form one.</summary>
    /// <param name="baseUrl">The absolute URL the nodes' routes are relative to.</param>
    /// <param name="nodes">The nodes, in any order; a parent may follow its children.</param>
    /// <returns>The tree, holding the nodes in the order given.</returns>
    /// <exception cref="ArgumentException">The base URL is relative, a key is blank or has an empty segment, a key
    /// segment is not lowercase English kebab-case (<c>[a-z0-9]+(-[a-z0-9]+)*</c>), a key or a native id repeats, a node sits deeper than <see cref="MaxDepth"/>, or a node's parent is missing.</exception>
    public static SourceCategoryTree Load(Uri baseUrl, IEnumerable<SourceCategoryNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(baseUrl);
        ArgumentNullException.ThrowIfNull(nodes);

        if (!baseUrl.IsAbsoluteUri)
            throw new ArgumentException($"The category tree's base URL '{baseUrl}' is not absolute.", nameof(baseUrl));

        var all = nodes.ToArray();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var nativeIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var node in all)
        {
            ArgumentNullException.ThrowIfNull(node, nameof(nodes));

            if (node.Key.Split('/').Any(string.IsNullOrWhiteSpace))
                throw Invalid($"The category key '{node.Key}' is blank or has an empty segment.");

            if (!KeyForm().IsMatch(node.Key))
                throw Invalid($"The category key '{node.Key}' is not lowercase English kebab-case segments.");

            if (!keys.Add(node.Key))
                throw Invalid($"The category key '{node.Key}' repeats.");

            if (!nativeIds.Add(node.NativeId))
                throw Invalid($"The native id '{node.NativeId}' of category '{node.Key}' repeats.");

            if (node.Depth > MaxDepth)
                throw Invalid($"The category '{node.Key}' sits at depth {node.Depth}, deeper than {MaxDepth}.");
        }

        var orphan = all.FirstOrDefault(node => node.ParentKey is { } parent && !keys.Contains(parent));

        if (orphan is not null)
            throw Invalid($"The category '{orphan.Key}' names the parent '{orphan.ParentKey}', which the tree lacks.");

        return new SourceCategoryTree(baseUrl, all);
    }

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyForm();

    private static ArgumentException Invalid(string message)
    {
        return new ArgumentException(message, "nodes");
    }
}
