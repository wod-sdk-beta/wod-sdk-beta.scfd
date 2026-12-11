using System.Collections.Frozen;
using System.Reflection;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Attributes;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Parsers;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Registries;

/// <summary>Holds one registry's categories: its own, the curated internal tree and the map between them.</summary>
/// <typeparam name="TExternal">The registry's external enum, such as <c>OlxExternalCategoryType</c>.</typeparam>
/// <typeparam name="TInternal">The registry's internal enum, such as <c>OlxInternalCategoryType</c>.</typeparam>
/// <remarks>Described in <c>engineering/development/source-categories.md</c>.</remarks>
public sealed class ContentSourceCategoryRegistry<TExternal, TInternal>
    where TExternal : struct, Enum
    where TInternal : struct, Enum
{
    private readonly Uri sourceUrl;
    private readonly FrozenDictionary<TExternal, string> routes;
    private readonly FrozenDictionary<string, TExternal> byPath;
    private readonly FrozenDictionary<TInternal, TInternal> parents;
    private readonly FrozenDictionary<TInternal, IReadOnlyList<TExternal>> mappings;
    private readonly FrozenDictionary<TInternal, IReadOnlyList<TInternal>> children;
    private readonly FrozenDictionary<TInternal, IReadOnlyList<TExternal>> covers;
    private readonly FrozenDictionary<TExternal, TInternal> owners;

    /// <summary>Initializes the categories of one registry from the attributes on its enums.</summary>
    /// <param name="sourceUrl">The absolute URL of the content source; a route's host is matched against its host.</param>
    /// <exception cref="ArgumentException"><paramref name="sourceUrl"/> is not an absolute URL.</exception>
    /// <exception cref="InvalidOperationException">An enum's declaration has the wrong shape.</exception>
    public ContentSourceCategoryRegistry(Uri sourceUrl)
    {
        ArgumentNullException.ThrowIfNull(sourceUrl);

        if (!sourceUrl.IsAbsoluteUri)
            throw new ArgumentException("Supply the content source's URL as an absolute URL.", nameof(sourceUrl));

        this.sourceUrl = sourceUrl;

        var externals = MembersOf<TExternal>();
        var internals = MembersOf<TInternal>();
        Dictionary<TExternal, string> routeMap = [];
        Dictionary<string, TExternal> pathMap = new(StringComparer.Ordinal);
        Dictionary<TInternal, TInternal> parentMap = [];
        Dictionary<TInternal, List<TExternal>> mappingMap = [];
        Dictionary<TInternal, List<TInternal>> childMap = [];
        Dictionary<TInternal, List<TExternal>> mappedMap = [];
        Dictionary<TInternal, IReadOnlyList<TExternal>> coverMap = [];
        Dictionary<TExternal, TInternal> ownerMap = [];

        foreach (var member in externals)
            ReadExternal(member, routeMap, pathMap);

        foreach (var member in internals)
        {
            childMap.Add(member, []);
            mappedMap.Add(member, []);
        }

        foreach (var member in internals)
            ReadInternal(member, parentMap, mappingMap);

        foreach (var (member, parent) in parentMap)
            childMap[parent].Add(member);

        foreach (var (member, list) in mappingMap)
        {
            foreach (var external in list)
            {
                if (routeMap.ContainsKey(external) && ownerMap.TryAdd(external, member))
                    mappedMap[member].Add(external);
            }
        }

        foreach (var member in internals)
            coverMap[member] = Covered(member, [], childMap, mappedMap).ToArray();

        routes = routeMap.ToFrozenDictionary();
        byPath = pathMap.ToFrozenDictionary(StringComparer.Ordinal);
        parents = parentMap.ToFrozenDictionary();
        mappings = mappingMap.ToFrozenDictionary(row => row.Key, row => (IReadOnlyList<TExternal>)row.Value.ToArray());
        children = childMap.ToFrozenDictionary(row => row.Key, row => (IReadOnlyList<TInternal>)row.Value.ToArray());
        covers = coverMap.ToFrozenDictionary();
        owners = ownerMap.ToFrozenDictionary();

        Routes = routes;
        Parents = parents;
        Mappings = mappings;
    }

    /// <summary>Gets the external routes, per <see cref="ContentSourceCategoryRouteAttribute"/>.</summary>
    public FrozenDictionary<TExternal, string> Routes { get; }

    /// <summary>Gets the internal parents, per <see cref="ContentSourceCategoryParentAttribute"/>.</summary>
    public FrozenDictionary<TInternal, TInternal> Parents { get; }

    /// <summary>Gets the externals each leaf merges, per <see cref="ContentSourceCategoryExternalsAttribute"/>.</summary>
    public FrozenDictionary<TInternal, IReadOnlyList<TExternal>> Mappings { get; }

    /// <summary>Gets the route of a source category, as declared.</summary>
    /// <param name="external">The source category.</param>
    /// <returns>The relative path on the source's host, such as <c>/nedvizhimost/kvartiry/</c>.</returns>
    /// <exception cref="ArgumentException">The category is no member of the enum, or has no route.</exception>
    public string RouteOf(TExternal external)
    {
        if (routes.TryGetValue(external, out var route))
            return route;

        throw Enum.IsDefined(external)
            ? new ArgumentException($"The external category {external} carries no route.", nameof(external))
            : LacksExternal(external);
    }

    /// <summary>Finds the source category whose route is, or is the deepest segment prefix of, a path or URL.</summary>
    /// <param name="pathOrUrl">A path or an absolute URL on the source's host.</param>
    /// <param name="external">The category, when one is found.</param>
    /// <returns>Whether a route matches; false for a URL on another host.</returns>
    public bool TryFindExternal(string pathOrUrl, out TExternal external)
    {
        ArgumentNullException.ThrowIfNull(pathOrUrl);

        external = default;

        if (ContentSourceCategoryPathParser.PathOf(sourceUrl, pathOrUrl) is not { } path)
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
    /// <exception cref="ArgumentException"><paramref name="category"/> is no member of the enum.</exception>
    public TInternal? ParentOf(TInternal category)
    {
        if (!children.ContainsKey(category))
            throw LacksInternal(category);

        return parents.TryGetValue(category, out var parent) ? parent : null;
    }

    /// <summary>Lists the children of an internal category.</summary>
    /// <param name="category">The internal category.</param>
    /// <returns>The children, in member order; empty for a leaf.</returns>
    /// <exception cref="ArgumentException"><paramref name="category"/> is no member of the enum.</exception>
    public IReadOnlyList<TInternal> ChildrenOf(TInternal category)
    {
        return children.TryGetValue(category, out var list) ? list : throw LacksInternal(category);
    }

    /// <summary>Lists the source categories an internal category covers: those it and its descendants map.</summary>
    /// <param name="category">The internal category.</param>
    /// <returns>The mapped categories: the category's own, then each child's in member order.</returns>
    /// <exception cref="ArgumentException"><paramref name="category"/> is no member of the enum.</exception>
    public IReadOnlyList<TExternal> ExternalsOf(TInternal category)
    {
        return covers.TryGetValue(category, out var list) ? list : throw LacksInternal(category);
    }

    /// <summary>Lists the routes to walk for an internal category.</summary>
    /// <param name="category">The internal category.</param>
    /// <returns>The routes of <see cref="ExternalsOf"/>, as declared.</returns>
    /// <exception cref="ArgumentException"><paramref name="category"/> is no member of the enum.</exception>
    public IReadOnlyList<string> RoutesFor(TInternal category)
    {
        return ExternalsOf(category).Select(external => routes[external]).ToArray();
    }

    /// <summary>Finds the internal leaf a source category falls under.</summary>
    /// <param name="external">The source category.</param>
    /// <returns>The internal leaf; null when neither it nor an ancestor is mapped, or it has no route.</returns>
    /// <exception cref="ArgumentException"><paramref name="external"/> is no member of the enum.</exception>
    public TInternal? InternalOf(TExternal external)
    {
        if (!Enum.IsDefined(external))
            throw LacksExternal(external);

        if (owners.TryGetValue(external, out var owner))
            return owner;

        return routes.TryGetValue(external, out var route)
            && ContentSourceCategoryPathParser.PathOf(sourceUrl, route) is { } path
            && TryFindOwnerAbove(path, out owner)
                ? owner
                : null;
    }

    private static List<TEnum> MembersOf<TEnum>()
        where TEnum : struct, Enum
    {
        var members = Enum.GetValues<TEnum>();

        foreach (var shared in members.GroupBy(member => member).Where(group => group.Count() > 1))
        {
            var named = Enum.GetNames<TEnum>().Where(name => Enum.Parse<TEnum>(name).Equals(shared.Key));
            var names = string.Join(", ", named);

            throw new InvalidOperationException(
                $"{typeof(TEnum).Name} members {names} share one value: give each member a value of its own.");
        }

        return [.. members];
    }

    private static T? AttributeOf<TEnum, T>(TEnum member)
        where TEnum : struct, Enum
        where T : Attribute
    {
        return typeof(TEnum).GetField(Enum.GetName(member)!)!.GetCustomAttribute<T>();
    }

    private static InvalidOperationException Misplaced<TEnum>(TEnum member, string attribute, string kind)
        where TEnum : struct, Enum
    {
        return new InvalidOperationException(
            $"{typeof(TEnum).Name}.{member} is a member of the {kind} enum: remove [{attribute}] from it.");
    }

    private static InvalidOperationException Undefined<TEnum>(TEnum member, string attribute, object argument)
        where TEnum : struct, Enum
    {
        var shown = argument is Enum named ? $"{named.GetType().Name} value {named}" : $"'{argument}'";

        return new InvalidOperationException(
            $"{typeof(TEnum).Name}.{member} has [{attribute}] with {shown}: name a defined member of the enum.");
    }

    private static ArgumentException LacksExternal(TExternal external)
    {
        return new ArgumentException($"The external categories lack {external}.", nameof(external));
    }

    private static ArgumentException LacksInternal(TInternal category)
    {
        return new ArgumentException($"The internal categories lack {category}.", nameof(category));
    }

    private void ReadExternal(TExternal member, Dictionary<TExternal, string> routeMap, Dictionary<string, TExternal> pathMap)
    {
        if (AttributeOf<TExternal, ContentSourceCategoryParentAttribute>(member) is not null)
            throw Misplaced(member, "ContentSourceCategoryParent", "external");

        if (AttributeOf<TExternal, ContentSourceCategoryExternalsAttribute>(member) is not null)
            throw Misplaced(member, "ContentSourceCategoryExternals", "external");

        if (AttributeOf<TExternal, ContentSourceCategoryRouteAttribute>(member) is not { } declared)
            return;

        routeMap.Add(member, declared.Route);

        if (ContentSourceCategoryPathParser.PathOf(sourceUrl, declared.Route) is { } path)
            pathMap.TryAdd(path, member);
    }

    private void ReadInternal(TInternal member, Dictionary<TInternal, TInternal> parentMap, Dictionary<TInternal, List<TExternal>> mappingMap)
    {
        if (AttributeOf<TInternal, ContentSourceCategoryRouteAttribute>(member) is not null)
            throw Misplaced(member, "ContentSourceCategoryRoute", "internal");

        if (AttributeOf<TInternal, ContentSourceCategoryParentAttribute>(member) is { } parent)
        {
            if (parent.Parent is not TInternal declared || !Enum.IsDefined(declared))
                throw Undefined(member, "ContentSourceCategoryParent", parent.Parent);

            parentMap.Add(member, declared);
        }

        if (AttributeOf<TInternal, ContentSourceCategoryExternalsAttribute>(member) is not { } merged)
            return;

        var list = new List<TExternal>();

        foreach (var argument in merged.Categories)
        {
            if (argument is not TExternal external || !Enum.IsDefined(external))
                throw Undefined(member, "ContentSourceCategoryExternals", argument);

            list.Add(external);
        }

        mappingMap.Add(member, list);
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

    private static IEnumerable<TExternal> Covered(
        TInternal category,
        HashSet<TInternal> visited,
        Dictionary<TInternal, List<TInternal>> childMap,
        Dictionary<TInternal, List<TExternal>> mappedMap)
    {
        if (!visited.Add(category))
            return [];

        return mappedMap[category].Concat(
            childMap[category].SelectMany(child => Covered(child, visited, childMap, mappedMap)));
    }
}
