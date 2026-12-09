using System.Diagnostics.CodeAnalysis;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Represents a source's own category tree (the external layer): its post source and its nodes, found by key,
/// native id or route, or listed by parent.</summary>
/// <remarks>Only <see cref="Load"/> builds one, from a <see cref="ExternalCategoryTreeSpec"/> its validator passed and
/// the URL of the post source, and the tree checks none of the spec's data. The tree keeps no host of its own: a
/// route's host is matched against the host of the source's URL. Lists keep the order the nodes were loaded
/// in.</remarks>
public sealed class ExternalCategoryTree : CategoryTree<ExternalCategorySpec>
{
    private readonly Dictionary<string, ExternalCategorySpec> byNativeId;
    private readonly Dictionary<string, ExternalCategorySpec> byRoute;

    private ExternalCategoryTree(ExternalCategoryTreeSpec spec, Uri sourceUrl)
        : base(spec.Categories)
    {
        PostSourceKey = spec.PostSourceKey;
        SourceUrl = sourceUrl;
        byNativeId = new Dictionary<string, ExternalCategorySpec>(StringComparer.Ordinal);
        byRoute = new Dictionary<string, ExternalCategorySpec>(StringComparer.Ordinal);

        foreach (var node in Nodes)
        {
            byNativeId.TryAdd(node.NativeId, node);

            if (CategoryRoute.PathOf(SourceUrl, node.Route) is { } path)
                byRoute.TryAdd(path, node);
        }
    }

    /// <summary>Gets the key of the post source the tree belongs to, such as <c>olx_uz_website</c>.</summary>
    public string PostSourceKey { get; }

    /// <summary>Gets the URL of the post source the tree belongs to, such as <c>https://www.olx.uz/</c>; a route's host
    /// is matched against its host.</summary>
    public Uri SourceUrl { get; }

    /// <summary>Finds a node by the source's own identifier.</summary>
    /// <param name="nativeId">The native id, such as OLX's <c>1147</c>.</param>
    /// <param name="node">The node, when the tree has it.</param>
    /// <returns>Whether the tree has the native id.</returns>
    public bool TryFindByNativeId(string nativeId, [NotNullWhen(true)] out ExternalCategorySpec? node)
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
    public bool TryFindByRoute(string route, [NotNullWhen(true)] out ExternalCategorySpec? node)
    {
        ArgumentNullException.ThrowIfNull(route);

        node = null;

        return CategoryRoute.PathOf(SourceUrl, route) is { } path && byRoute.TryGetValue(path, out node);
    }

    /// <summary>Builds a tree from its spec.</summary>
    /// <param name="spec">The tree's spec, which must have passed its validator.</param>
    /// <param name="sourceUrl">The absolute URL of the post source the tree belongs to, such as the <c>Url</c> of
    /// its spec; a route's host is matched against its host.</param>
    /// <returns>The tree, holding the categories in the order given.</returns>
    /// <exception cref="ArgumentException"><paramref name="sourceUrl"/> is not an absolute URL.</exception>
    public static ExternalCategoryTree Load(ExternalCategoryTreeSpec spec, Uri sourceUrl)
    {
        ArgumentNullException.ThrowIfNull(spec);
        ArgumentNullException.ThrowIfNull(sourceUrl);

        if (!sourceUrl.IsAbsoluteUri)
            throw new ArgumentException("Supply the post source's URL as an absolute URL.", nameof(sourceUrl));

        return new ExternalCategoryTree(spec, sourceUrl);
    }
}
