using System.Reflection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Holds one registry's categories: the source's own, the curated internal tree and the map between them.</summary>
/// <typeparam name="TExternal">The registry's external category enum, such as <c>OlxExternalCategoryType</c>.</typeparam>
/// <typeparam name="TInternal">The registry's internal category enum, such as <c>OlxInternalCategoryType</c>.</typeparam>
/// <remarks>
/// - The categories live on the enums as attributes, read once at construction in member order:
///   <see cref="CategoryRouteAttribute"/> gives an external member its route; <see cref="ParentCategoryAttribute"/> gives an
///   internal member its parent; <see cref="ExternalCategoriesAttribute"/> gives an internal leaf the external members it
///   covers, each with its whole route subtree.
/// - A parent gets everything its descendants map. An external mapped by two internals belongs to the first in member order.
/// - A declaration-shape error throws <see cref="InvalidOperationException"/> at construction, as the compiler would if it
///   could: two members of an enum sharing a value, an attribute argument that is no defined member of its enum, or an
///   attribute on the wrong enum.
/// - Every other rule break never throws: a member without a route has no entry in <see cref="Routes"/>, and the registry's
///   unit test runs <c>PostSourceCategoriesValidator</c> over <see cref="Routes"/>, <see cref="Parents"/> and
///   <see cref="Mappings"/>.
/// - A lookup of a value that is no member of the enum throws <see cref="ArgumentException"/>.
/// </remarks>
public sealed class PostSourceCategories<TExternal, TInternal>
    where TExternal : struct, Enum
    where TInternal : struct, Enum
{
    private readonly Uri sourceUrl;
    private readonly Dictionary<TExternal, string> routes = [];
    private readonly Dictionary<string, TExternal> byPath = new(StringComparer.Ordinal);
    private readonly Dictionary<TInternal, TInternal> parents = [];
    private readonly Dictionary<TInternal, IReadOnlyList<TExternal>> mappings = [];
    private readonly Dictionary<TInternal, List<TInternal>> children = [];
    private readonly Dictionary<TInternal, List<TExternal>> mapped = [];
    private readonly Dictionary<TInternal, List<TExternal>> covers = [];
    private readonly Dictionary<TExternal, TInternal> owners = [];

    /// <summary>Initializes the categories of one registry from the attributes on its enums.</summary>
    /// <param name="sourceUrl">The absolute URL of the post source; a route's host is matched against its host.</param>
    /// <exception cref="ArgumentException"><paramref name="sourceUrl"/> is not an absolute URL.</exception>
    /// <exception cref="InvalidOperationException">An enum's declaration has the wrong shape: two members share a value, an
    /// attribute argument is no defined member of its enum, or an attribute sits on the wrong enum.</exception>
    public PostSourceCategories(Uri sourceUrl)
    {
        ArgumentNullException.ThrowIfNull(sourceUrl);

        if (!sourceUrl.IsAbsoluteUri)
            throw new ArgumentException("Supply the post source's URL as an absolute URL.", nameof(sourceUrl));

        this.sourceUrl = sourceUrl;

        var externals = MembersOf<TExternal>();
        var internals = MembersOf<TInternal>();

        foreach (var member in externals)
            ReadExternal(member);

        foreach (var member in internals)
        {
            children.Add(member, []);
            mapped.Add(member, []);
        }

        foreach (var member in internals)
            ReadInternal(member);

        foreach (var (member, parent) in parents)
            children[parent].Add(member);

        foreach (var (member, list) in mappings)
        {
            foreach (var external in list)
            {
                if (routes.ContainsKey(external) && owners.TryAdd(external, member))
                    mapped[member].Add(external);
            }
        }

        foreach (var member in internals)
            covers[member] = [.. Covered(member, [])];

        Routes = routes;
        Parents = parents;
        Mappings = mappings;
    }

    /// <summary>Gets the routes of the external categories that carry a <see cref="CategoryRouteAttribute"/>, in member
    /// order.</summary>
    public IReadOnlyDictionary<TExternal, string> Routes { get; }

    /// <summary>Gets the parents of the internal categories that carry a <see cref="ParentCategoryAttribute"/>, in member
    /// order; a top category has no entry.</summary>
    public IReadOnlyDictionary<TInternal, TInternal> Parents { get; }

    /// <summary>Gets the external categories of the internal categories that carry an
    /// <see cref="ExternalCategoriesAttribute"/>, in member order; each list is as written, duplicates kept.</summary>
    public IReadOnlyDictionary<TInternal, IReadOnlyList<TExternal>> Mappings { get; }

    /// <summary>Gets the route of a source category, as declared.</summary>
    /// <param name="external">The source category.</param>
    /// <returns>The relative path on the source's host, such as <c>/nedvizhimost/kvartiry/</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="external"/> is no member of the enum, or carries no
    /// route.</exception>
    public string RouteOf(TExternal external)
    {
        if (routes.TryGetValue(external, out var route))
            return route;

        throw Enum.IsDefined(external)
            ? new ArgumentException($"The external category {external} carries no route.", nameof(external))
            : LacksExternal(external);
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

        if (CategoryPaths.PathOf(sourceUrl, pathOrUrl) is not { } path)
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
    /// <returns>The mapped categories: the category's own, then each child's in member order; each covers its whole route
    /// subtree.</returns>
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

    /// <summary>Finds the internal leaf a source category falls under: the one that maps the category or its nearest route
    /// ancestor.</summary>
    /// <param name="external">The source category.</param>
    /// <returns>The internal leaf; null when neither the category nor an ancestor is mapped, or the category carries no
    /// route.</returns>
    /// <exception cref="ArgumentException"><paramref name="external"/> is no member of the enum.</exception>
    public TInternal? InternalOf(TExternal external)
    {
        if (!Enum.IsDefined(external))
            throw LacksExternal(external);

        if (owners.TryGetValue(external, out var owner))
            return owner;

        return routes.TryGetValue(external, out var route)
            && CategoryPaths.PathOf(sourceUrl, route) is { } path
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

    private void ReadExternal(TExternal member)
    {
        if (AttributeOf<TExternal, ParentCategoryAttribute>(member) is not null)
            throw Misplaced(member, "ParentCategory", "external");

        if (AttributeOf<TExternal, ExternalCategoriesAttribute>(member) is not null)
            throw Misplaced(member, "ExternalCategories", "external");

        if (AttributeOf<TExternal, CategoryRouteAttribute>(member) is not { } declared)
            return;

        routes.Add(member, declared.Route);

        if (CategoryPaths.PathOf(sourceUrl, declared.Route) is { } path)
            byPath.TryAdd(path, member);
    }

    private void ReadInternal(TInternal member)
    {
        if (AttributeOf<TInternal, CategoryRouteAttribute>(member) is not null)
            throw Misplaced(member, "CategoryRoute", "internal");

        if (AttributeOf<TInternal, ParentCategoryAttribute>(member) is { } parent)
        {
            if (parent.Parent is not TInternal declared || !Enum.IsDefined(declared))
                throw Undefined(member, "ParentCategory", parent.Parent);

            parents.Add(member, declared);
        }

        if (AttributeOf<TInternal, ExternalCategoriesAttribute>(member) is not { } merged)
            return;

        var list = new List<TExternal>();

        foreach (var argument in merged.Categories)
        {
            if (argument is not TExternal external || !Enum.IsDefined(external))
                throw Undefined(member, "ExternalCategories", argument);

            list.Add(external);
        }

        mappings.Add(member, list);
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
}
