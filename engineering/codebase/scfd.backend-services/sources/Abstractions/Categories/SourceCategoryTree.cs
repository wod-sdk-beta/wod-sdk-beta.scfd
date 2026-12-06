using System.Diagnostics.CodeAnalysis;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Represents a source's own category tree (the external layer): its base URL and its nodes, found by key,
/// native id or route, or listed by parent.</summary>
/// <remarks>Only <see cref="Load"/> builds one, so every tree in hand is whole: each parent exists, and keys, native
/// ids and routes are unique. Lists keep the order the nodes were loaded in.</remarks>
public sealed class SourceCategoryTree : CategoryTree<SourceCategoryNode>
{
    private readonly Dictionary<string, SourceCategoryNode> byNativeId;
    private readonly Dictionary<string, SourceCategoryNode> byRoute;

    private SourceCategoryTree(Uri baseUrl, SourceCategoryNode[] nodes)
        : base(nodes)
    {
        BaseUrl = baseUrl;
        byNativeId = new Dictionary<string, SourceCategoryNode>(StringComparer.Ordinal);
        byRoute = new Dictionary<string, SourceCategoryNode>(StringComparer.Ordinal);

        foreach (var node in Nodes)
        {
            if (node.NativeId is null || !byNativeId.TryAdd(node.NativeId, node))
                throw Invalid($"The native id '{node.NativeId}' of category '{node.Key}' repeats.");

            var path = node.Route is null ? null : PathOf(node.Route);

            if (path is null)
                throw Invalid($"The route '{node.Route}' of category '{node.Key}' is not a path.");

            if (!byRoute.TryAdd(path, node))
                throw Invalid($"The route '{node.Route}' of category '{node.Key}' repeats.");
        }
    }

    /// <summary>Gets the absolute URL every node's route is relative to, such as <c>https://www.olx.uz/</c>.</summary>
    public Uri BaseUrl { get; }

    /// <summary>Finds a node by the source's own identifier.</summary>
    /// <param name="nativeId">The native id, such as OLX's <c>1147</c>.</param>
    /// <param name="node">The node, when the tree has it.</param>
    /// <returns>Whether the tree has the native id.</returns>
    public bool TryFindByNativeId(string nativeId, [NotNullWhen(true)] out SourceCategoryNode? node)
    {
        ArgumentNullException.ThrowIfNull(nativeId);

        return byNativeId.TryGetValue(nativeId, out node);
    }

    /// <summary>Finds the node whose listing page a route or URL names.</summary>
    /// <param name="route">A route, such as <c>/nedvizhimost/kvartiry/</c>, or an absolute URL on the tree's host, such
    /// as <c>https://www.olx.uz/nedvizhimost/kvartiry/?page=2</c>. The query, the fragment, a trailing <c>/</c> and a
    /// leading <c>www.</c> on the host do not matter.</param>
    /// <param name="node">The node, when the tree has the route.</param>
    /// <returns>Whether the tree has the route; false for a URL on another host.</returns>
    public bool TryFindByRoute(string route, [NotNullWhen(true)] out SourceCategoryNode? node)
    {
        ArgumentNullException.ThrowIfNull(route);

        node = null;

        return PathOf(route) is { } path && byRoute.TryGetValue(path, out node);
    }

    /// <summary>Builds a tree from its nodes, after checking that they form one.</summary>
    /// <param name="baseUrl">The absolute URL the nodes' routes are relative to.</param>
    /// <param name="nodes">The nodes, in any order; a parent may follow its children.</param>
    /// <returns>The tree, holding the nodes in the order given.</returns>
    /// <exception cref="ArgumentException">The base URL is relative, a key is blank or has an empty segment, a key
    /// segment is not lowercase English kebab-case (<c>[a-z0-9]+(-[a-z0-9]+)*</c>), a key, a native id or a route
    /// repeats, a route is not a path, a node sits deeper than <see cref="CategoryTree{TNode}.MaxDepth"/>, or a node's
    /// parent is missing.</exception>
    public static SourceCategoryTree Load(Uri baseUrl, IEnumerable<SourceCategoryNode> nodes)
    {
        ArgumentNullException.ThrowIfNull(baseUrl);
        ArgumentNullException.ThrowIfNull(nodes);

        if (!baseUrl.IsAbsoluteUri)
            throw new ArgumentException($"The category tree's base URL '{baseUrl}' is not absolute.", nameof(baseUrl));

        return new SourceCategoryTree(baseUrl, nodes.ToArray());
    }

    private string? PathOf(string route)
    {
        if (Uri.TryCreate(route, UriKind.Absolute, out var absolute)
            && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
        {
            return string.Equals(HostOf(absolute), HostOf(BaseUrl), StringComparison.OrdinalIgnoreCase)
                ? Normalize(absolute.AbsolutePath)
                : null;
        }

        var end = route.IndexOfAny(['?', '#']);
        var path = end < 0 ? route : route[..end];

        return Uri.TryCreate(path, UriKind.Relative, out var relative)
            && Uri.TryCreate(BaseUrl, relative, out var resolved)
                ? Normalize(resolved.AbsolutePath)
                : null;
    }

    private static string HostOf(Uri url)
    {
        return url.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? url.Host[4..] : url.Host;
    }

    private static string Normalize(string path)
    {
        var trimmed = path.TrimEnd('/');

        return trimmed.Length == 0 ? "/" : trimmed;
    }
}
