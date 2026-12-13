using System.Collections.Frozen;
using System.Reflection;

namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Reads the routes of an enum's members and how they nest.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
/// <typeparam name="TEnum">The routed enum, whose members carry <see cref="EnumRouteAttribute"/>.</typeparam>
public static class EnumRoutes<TEnum> where TEnum : struct, Enum
{
    private static readonly Lazy<RouteMaps<TEnum>> Maps = new(Read);
    private static readonly Lazy<string?> DeclaredPattern = new(ReadPattern);

    /// <summary>Gets the route format the enum declares, as written; null when it declares none.</summary>
    public static string? Pattern => DeclaredPattern.Value;

    /// <summary>Gets the route each member declares, as written; a member that carries none is no key.</summary>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static FrozenDictionary<TEnum, string> Routes => Maps.Value.Routes;

    /// <summary>Gets the member at each declared route: the first declared member that declares it; ordinal keys.</summary>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static FrozenDictionary<string, TEnum> Members => Maps.Value.Members;

    /// <summary>Gets the parent of each routed member: the member at the nearest route its own route nests under.</summary>
    /// <remarks>A member whose route nests under no declared route, and a member that carries no route, is no key.</remarks>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static FrozenDictionary<TEnum, TEnum> Parents => Maps.Value.Parents;

    /// <summary>Gets the children of every routed member, in declaration order; a leaf's list is empty.</summary>
    /// <remarks>A member that carries no route is no key.</remarks>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static FrozenDictionary<TEnum, IReadOnlyList<TEnum>> Children => Maps.Value.Children;

    /// <summary>Gets the route of a member.</summary>
    /// <param name="value">The member.</param>
    /// <returns>The route its <see cref="EnumRouteAttribute"/> declares, as written; null when it carries none.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static string? RouteOf(TEnum value)
    {
        var maps = Maps.Value;

        if (maps.Routes.TryGetValue(value, out var route))
            return route;

        return maps.Defined.Contains(value) ? null : throw Lacks(value);
    }

    /// <summary>Finds the member at a route, compared exactly.</summary>
    /// <param name="route">The route, spelled as declared.</param>
    /// <param name="member">The first declared member that declares the route, when one does.</param>
    /// <returns>Whether a member declares the route; false for any other spelling of it.</returns>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static bool TryFind(string route, out TEnum member)
    {
        ArgumentNullException.ThrowIfNull(route);

        return Maps.Value.Members.TryGetValue(route, out member);
    }

    /// <summary>Finds the member at a route, else at the deepest declared route it nests under.</summary>
    /// <param name="route">The route, such as <c>/elektronika/telefony/tashkent/</c>.</param>
    /// <param name="member">The member at the route itself, else at its longest declared prefix, when one is declared.</param>
    /// <returns>Whether the route or one of its prefixes ending in <c>/</c> is declared.</returns>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static bool TryFindDeepest(string route, out TEnum member)
    {
        ArgumentNullException.ThrowIfNull(route);

        var members = Maps.Value.Members;

        if (members.TryGetValue(route, out member))
            return true;

        foreach (var prefix in PrefixesOf(route))
        {
            if (members.TryGetValue(prefix, out member))
                return true;
        }

        return false;
    }

    /// <summary>Gets the parent of a member: the member at the nearest declared route its own route nests under.</summary>
    /// <param name="value">The member.</param>
    /// <returns>The parent; null when its route nests under no declared route, or it carries no route.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static TEnum? ParentOf(TEnum value)
    {
        var maps = Maps.Value;

        if (maps.Parents.TryGetValue(value, out var parent))
            return parent;

        return maps.Defined.Contains(value) ? null : throw Lacks(value);
    }

    /// <summary>Lists the children of a member: the members whose parent it is.</summary>
    /// <param name="value">The member.</param>
    /// <returns>The children, in declaration order; empty for a leaf and for a member that carries no route.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">An <see cref="EnumRouteAttribute"/> declares a null route.</exception>
    public static IReadOnlyList<TEnum> ChildrenOf(TEnum value)
    {
        var maps = Maps.Value;

        if (maps.Children.TryGetValue(value, out var list))
            return list;

        return maps.Defined.Contains(value) ? [] : throw Lacks(value);
    }

    private static string? ReadPattern()
    {
        return typeof(TEnum).GetCustomAttribute<EnumRoutePatternAttribute>()?.Pattern;
    }

    private static RouteMaps<TEnum> Read()
    {
        HashSet<TEnum> seen = [];
        List<(TEnum Member, string Route)> declared = [];

        foreach (var field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var member = (TEnum)Enum.ToObject(typeof(TEnum), field.GetRawConstantValue()!);

            if (!seen.Add(member) || field.GetCustomAttribute<EnumRouteAttribute>() is not { } attribute)
                continue;

            declared.Add((member, attribute.Route ?? throw Unrouted(member)));
        }

        Dictionary<string, TEnum> members = new(StringComparer.Ordinal);

        foreach (var (member, route) in declared)
            members.TryAdd(route, member);

        Dictionary<TEnum, TEnum> parents = [];
        Dictionary<TEnum, List<TEnum>> children = declared.ToDictionary(row => row.Member, _ => new List<TEnum>());

        foreach (var (member, route) in declared)
        {
            foreach (var prefix in PrefixesOf(route))
            {
                if (!members.TryGetValue(prefix, out var parent))
                    continue;

                parents.Add(member, parent);
                children[parent].Add(member);
                break;
            }
        }

        return new RouteMaps<TEnum>(
            seen.ToFrozenSet(),
            declared.ToFrozenDictionary(row => row.Member, row => row.Route),
            members.ToFrozenDictionary(StringComparer.Ordinal),
            parents.ToFrozenDictionary(),
            children.ToFrozenDictionary(row => row.Key, row => (IReadOnlyList<TEnum>)row.Value.ToArray()));
    }

    /// <summary>Lists the proper prefixes of a route that end in <c>/</c>, longest first.</summary>
    private static IEnumerable<string> PrefixesOf(string route)
    {
        var end = route.Length - 1;

        while (end > 0 && (end = route.LastIndexOf('/', end - 1)) >= 0)
            yield return route[..(end + 1)];
    }

    private static InvalidOperationException Unrouted(TEnum member)
    {
        return new InvalidOperationException($"{typeof(TEnum).Name}.{member} has [EnumRoute] with a null route: give it the member's route.");
    }

    private static ArgumentException Lacks(TEnum value)
    {
        return new ArgumentException($"{typeof(TEnum).Name} has no member {value}.", nameof(value));
    }
}

internal sealed record RouteMaps<TEnum>(
    FrozenSet<TEnum> Defined,
    FrozenDictionary<TEnum, string> Routes,
    FrozenDictionary<string, TEnum> Members,
    FrozenDictionary<TEnum, TEnum> Parents,
    FrozenDictionary<TEnum, IReadOnlyList<TEnum>> Children) where TEnum : struct, Enum;
