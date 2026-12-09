namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Holds one registry's categories: the source's own, the curated internal tree and the mapper between
/// them.</summary>
/// <typeparam name="TExternal">The registry's external category enum, such as <c>OlxExternalCategoryType</c>.</typeparam>
/// <typeparam name="TInternal">The registry's internal category enum, such as <c>OlxInternalCategoryType</c>.</typeparam>
/// <remarks>
/// - An external category is an enum member and its route; an internal category is an enum member and its parent; the
///   mapper gives each internal leaf the external members it covers, each with its whole route subtree.
/// - A parent gets everything its descendants map.
/// - The class checks no declaration: a bad one does not throw, the first row of a member wins, and the registry's
///   unit test runs <c>PostSourceCategoriesValidator</c> over <see cref="Externals"/>, <see cref="Internals"/> and
///   <see cref="Mapper"/>. Lists keep the order the declarations were given in.
/// - A lookup of a member the registry did not declare throws <see cref="ArgumentException"/>.
/// </remarks>
public sealed class PostSourceCategories<TExternal, TInternal>
    where TExternal : struct, Enum
    where TInternal : struct, Enum
{
    private readonly Uri sourceUrl;
    private readonly Dictionary<TExternal, string> routes = [];
    private readonly Dictionary<string, TExternal> byPath = new(StringComparer.Ordinal);
    private readonly Dictionary<TInternal, TInternal?> parents = [];
    private readonly Dictionary<TInternal, List<TInternal>> children = [];
    private readonly Dictionary<TInternal, List<TExternal>> mapped = [];
    private readonly Dictionary<TInternal, List<TExternal>> covers = [];
    private readonly Dictionary<TExternal, TInternal> owners = [];

    /// <summary>Initializes the categories of one registry.</summary>
    /// <param name="sourceUrl">The absolute URL of the post source; a route's host is matched against its host.</param>
    /// <param name="external">The source's own categories, in declaration order.</param>
    /// <param name="internals">The internal categories, in declaration order; a parent may follow its children.</param>
    /// <param name="mapper">The map from each declared internal category to the external members it covers.</param>
    /// <exception cref="ArgumentException"><paramref name="sourceUrl"/> is not an absolute URL.</exception>
    public PostSourceCategories(
        Uri sourceUrl,
        IReadOnlyList<ExternalCategory<TExternal>> external,
        IReadOnlyList<InternalCategory<TInternal>> internals,
        IPostSourceCategoryMapper<TInternal, TExternal> mapper)
    {
        ArgumentNullException.ThrowIfNull(sourceUrl);
        ArgumentNullException.ThrowIfNull(external);
        ArgumentNullException.ThrowIfNull(internals);
        ArgumentNullException.ThrowIfNull(mapper);

        if (!sourceUrl.IsAbsoluteUri)
            throw new ArgumentException("Supply the post source's URL as an absolute URL.", nameof(sourceUrl));

        this.sourceUrl = sourceUrl;
        Mapper = mapper;
        Externals = [.. external];
        Internals = [.. internals];

        foreach (var category in Externals)
        {
            ArgumentNullException.ThrowIfNull(category, nameof(external));

            if (routes.TryAdd(category.Category, category.Route) && CategoryRoute.PathOf(sourceUrl, category.Route) is { } path)
                byPath.TryAdd(path, category.Category);
        }

        var declared = new List<TInternal>();

        foreach (var category in Internals)
        {
            ArgumentNullException.ThrowIfNull(category, nameof(internals));

            if (!parents.TryAdd(category.Category, category.Parent))
                continue;

            declared.Add(category.Category);
            children.Add(category.Category, []);
            mapped.Add(category.Category, []);
        }

        foreach (var category in declared)
        {
            if (parents[category] is { } parent && children.TryGetValue(parent, out var siblings))
                siblings.Add(category);
        }

        foreach (var category in declared)
        {
            var merged = mapper.Map(category);

            ArgumentNullException.ThrowIfNull(merged, nameof(mapper));

            foreach (var member in merged)
            {
                if (routes.ContainsKey(member) && owners.TryAdd(member, category))
                    mapped[category].Add(member);
            }
        }

        foreach (var category in declared)
            covers[category] = [.. Covered(category, [])];
    }

    /// <summary>Gets the source's own categories, as declared.</summary>
    public IReadOnlyList<ExternalCategory<TExternal>> Externals { get; }

    /// <summary>Gets the internal categories, as declared.</summary>
    public IReadOnlyList<InternalCategory<TInternal>> Internals { get; }

    /// <summary>Gets the map from each internal category to the external categories it merges.</summary>
    public IPostSourceCategoryMapper<TInternal, TExternal> Mapper { get; }

    /// <summary>Gets the route of a source category, as declared.</summary>
    /// <param name="external">The source category.</param>
    /// <returns>The relative path on the source's host, such as <c>/nedvizhimost/kvartiry/</c>.</returns>
    /// <exception cref="ArgumentException">The registry did not declare <paramref name="external"/>.</exception>
    public string RouteOf(TExternal external)
    {
        return routes.TryGetValue(external, out var route)
            ? route
            : throw new ArgumentException($"The external categories lack {external}.", nameof(external));
    }

    /// <summary>Finds the source category whose route is, or is the deepest segment prefix of, a path or URL.</summary>
    /// <param name="pathOrUrl">A path such as <c>/nedvizhimost/kvartiry/prodazha/tashkent/</c>, or an absolute URL on the
    /// source's host; the query, the fragment, a trailing <c>/</c> and a leading <c>www.</c> on the host do not matter.</param>
    /// <param name="external">The category, when one is found.</param>
    /// <returns>Whether a route matches; false for a URL on another host.</returns>
    public bool TryFindExternal(string pathOrUrl, out TExternal external)
    {
        ArgumentNullException.ThrowIfNull(pathOrUrl);

        external = default;

        if (CategoryRoute.PathOf(sourceUrl, pathOrUrl) is not { } path)
            return false;

        while (!byPath.TryGetValue(path, out external))
        {
            if (path == "/")
                return false;

            var cut = path.LastIndexOf('/');
            path = cut <= 0 ? "/" : path[..cut];
        }

        return true;
    }

    /// <summary>Gets the parent of an internal category.</summary>
    /// <param name="category">The internal category.</param>
    /// <returns>The parent; null for a top category.</returns>
    /// <exception cref="ArgumentException">The registry did not declare <paramref name="category"/>.</exception>
    public TInternal? ParentOf(TInternal category)
    {
        return parents.TryGetValue(category, out var parent) ? parent : throw Lacks(category);
    }

    /// <summary>Lists the children of an internal category.</summary>
    /// <param name="category">The internal category.</param>
    /// <returns>The children, in declaration order; empty for a leaf.</returns>
    /// <exception cref="ArgumentException">The registry did not declare <paramref name="category"/>.</exception>
    public IReadOnlyList<TInternal> ChildrenOf(TInternal category)
    {
        return children.TryGetValue(category, out var list) ? list : throw Lacks(category);
    }

    /// <summary>Lists the source categories an internal category covers: those it and its descendants map.</summary>
    /// <param name="category">The internal category.</param>
    /// <returns>The mapped categories: the category's own, then each child's in declaration order; each covers its whole route
    /// subtree.</returns>
    /// <exception cref="ArgumentException">The registry did not declare <paramref name="category"/>.</exception>
    public IReadOnlyList<TExternal> ExternalsOf(TInternal category)
    {
        return covers.TryGetValue(category, out var list) ? list : throw Lacks(category);
    }

    /// <summary>Lists the routes to walk for an internal category.</summary>
    /// <param name="category">The internal category.</param>
    /// <returns>The routes of <see cref="ExternalsOf"/>, as declared.</returns>
    /// <exception cref="ArgumentException">The registry did not declare <paramref name="category"/>.</exception>
    public IReadOnlyList<string> RoutesFor(TInternal category)
    {
        return ExternalsOf(category).Select(external => routes[external]).ToArray();
    }

    /// <summary>Finds the internal leaf a source category falls under: the one that maps the category or its nearest route
    /// ancestor.</summary>
    /// <param name="external">The source category.</param>
    /// <returns>The internal leaf; null when neither the category nor an ancestor is mapped.</returns>
    /// <exception cref="ArgumentException">The registry did not declare <paramref name="external"/>.</exception>
    public TInternal? InternalOf(TExternal external)
    {
        if (!routes.TryGetValue(external, out var route))
            throw new ArgumentException($"The external categories lack {external}.", nameof(external));

        if (owners.TryGetValue(external, out var owner))
            return owner;

        return CategoryRoute.PathOf(sourceUrl, route) is { } path && TryFindOwnerAbove(path, out owner) ? owner : null;
    }

    private bool TryFindOwnerAbove(string path, out TInternal owner)
    {
        owner = default;

        while (path != "/")
        {
            var cut = path.LastIndexOf('/');
            path = cut <= 0 ? "/" : path[..cut];

            if (byPath.TryGetValue(path, out var ancestor) && owners.TryGetValue(ancestor, out owner))
                return true;
        }

        return false;
    }

    private IEnumerable<TExternal> Covered(TInternal category, HashSet<TInternal> visited)
    {
        if (!visited.Add(category))
            return [];

        return mapped[category].Concat(children[category].SelectMany(child => Covered(child, visited)));
    }

    private static ArgumentException Lacks(TInternal category)
    {
        return new ArgumentException($"The internal categories lack {category}.", nameof(category));
    }
}
