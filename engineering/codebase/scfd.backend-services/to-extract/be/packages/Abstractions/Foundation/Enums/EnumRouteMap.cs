using System.Collections.Frozen;

namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Reads which target covers a routed source member: a mapped source covers its whole route subtree.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
/// <typeparam name="TSource">The routed source enum, whose members carry <see cref="EnumRouteAttribute"/>.</typeparam>
/// <typeparam name="TTarget">The enum mapped to, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
public static class EnumRouteMap<TSource, TTarget>
    where TSource : struct, Enum
    where TTarget : struct, Enum
{
    private static readonly Lazy<RouteMapMaps<TSource, TTarget>> Maps = new(Read);

    /// <summary>Gets the target that covers a source member.</summary>
    /// <param name="source">The source member.</param>
    /// <returns>The target of the member or its nearest mapped route ancestor; null when none is mapped.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> is no member of the source enum.</exception>
    /// <exception cref="InvalidOperationException">A declaration a kernel reader cannot read.</exception>
    public static TTarget? TargetOf(TSource source)
    {
        var maps = Maps.Value;

        if (!maps.SourceMembers.Contains(source))
            throw Lacks(source, nameof(source));

        return maps.Targets.TryGetValue(source, out var target) ? target : null;
    }

    /// <summary>Gets the target that covers a source member now: its own, else the nearest on its successor chains.</summary>
    /// <param name="source">The source member.</param>
    /// <returns>Its <see cref="TargetOf"/>, else the first successor's, retired ones included; null when none.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> is no member of the source enum.</exception>
    /// <exception cref="InvalidOperationException">A declaration a kernel reader cannot read.</exception>
    public static TTarget? CurrentTargetOf(TSource source)
    {
        var maps = Maps.Value;

        if (!maps.SourceMembers.Contains(source))
            throw Lacks(source, nameof(source));

        return maps.CurrentTargets.TryGetValue(source, out var target) ? target : null;
    }

    /// <summary>Lists the routed sources a target and its descendants map.</summary>
    /// <param name="target">The target member.</param>
    /// <returns>Its own, then each child's, once each, in declaration order; a source maps to one target.</returns>
    /// <exception cref="ArgumentException"><paramref name="target"/> is no member of the target enum.</exception>
    /// <exception cref="InvalidOperationException">A declaration a kernel reader cannot read.</exception>
    public static IReadOnlyList<TSource> SourcesOf(TTarget target)
    {
        return Maps.Value.Sources.TryGetValue(target, out var list) ? list : throw Lacks(target, nameof(target));
    }

    /// <summary>Lists the routes of the live mapped sources of a target.</summary>
    /// <param name="target">The target member.</param>
    /// <returns>The routes of <see cref="SourcesOf"/> but the retired, distinct, in declaration order.</returns>
    /// <exception cref="ArgumentException"><paramref name="target"/> is no member of the target enum.</exception>
    /// <exception cref="InvalidOperationException">A declaration a kernel reader cannot read.</exception>
    public static IReadOnlyList<string> RoutesOf(TTarget target)
    {
        return Maps.Value.Routes.TryGetValue(target, out var list) ? list : throw Lacks(target, nameof(target));
    }

    private static RouteMapMaps<TSource, TTarget> Read()
    {
        // Two members that share a value give it once: the first declared name keys it.
        List<TSource> sources = [.. Enum.GetValues<TSource>().Distinct()];
        List<TTarget> targets = [.. Enum.GetValues<TTarget>().Distinct()];
        var children = EnumTree<TTarget>.Children;
        var listed = EnumMap<TSource, TTarget>.Targets;
        var routes = EnumRoutes<TSource>.Routes;

        // A routed source belongs to the first target that lists it, which maps it once, with its whole route subtree.
        var owners = routes.Keys
            .Where(listed.ContainsKey)
            .ToDictionary(source => source, source => listed[source]);
        var mapped = targets.ToDictionary(
            target => target,
            target => (IReadOnlyList<TSource>)EnumMap<TSource, TTarget>.SourcesOf(target)
                .Distinct()
                .Where(source => owners.TryGetValue(source, out var owner) && EqualityComparer<TTarget>.Default.Equals(owner, target))
                .ToArray());
        Dictionary<TTarget, IReadOnlyList<TSource>> covers = [];

        foreach (var target in targets)
            covers[target] = Covered(target, [], children, mapped).ToArray();

        Dictionary<TSource, TTarget> resolved = [];

        foreach (var source in sources)
        {
            if (NearestOwnerOf(source, owners) is { } owner)
                resolved.Add(source, owner);
        }

        Dictionary<TSource, TTarget> currents = [];

        foreach (var source in sources)
        {
            if (CurrentOwnerOf(source, resolved) is { } owner)
                currents.Add(source, owner);
        }

        return new RouteMapMaps<TSource, TTarget>(
            sources.ToFrozenSet(),
            resolved.ToFrozenDictionary(),
            currents.ToFrozenDictionary(),
            covers.ToFrozenDictionary(),
            covers.ToFrozenDictionary(
                row => row.Key,
                row => (IReadOnlyList<string>)row.Value.Where(IsLive).Select(source => routes[source]).Distinct().ToArray()));
    }

    private static IEnumerable<TSource> Covered(
        TTarget target,
        HashSet<TTarget> visited,
        FrozenDictionary<TTarget, IReadOnlyList<TTarget>> childMap,
        Dictionary<TTarget, IReadOnlyList<TSource>> mapped)
    {
        if (!visited.Add(target))
            return [];

        return mapped[target].Concat(childMap[target].SelectMany(child => Covered(child, visited, childMap, mapped)));
    }

    private static TTarget? NearestOwnerOf(TSource source, Dictionary<TSource, TTarget> owners)
    {
        if (owners.TryGetValue(source, out var owner))
            return owner;

        // The route nesting is EnumRoutes', on / segment boundaries.
        for (var above = EnumRoutes<TSource>.ParentOf(source); above is { } ancestor; above = EnumRoutes<TSource>.ParentOf(ancestor))
        {
            if (owners.TryGetValue(ancestor, out owner))
                return owner;
        }

        return null;
    }

    private static TTarget? CurrentOwnerOf(TSource source, Dictionary<TSource, TTarget> resolved)
    {
        return resolved.TryGetValue(source, out var own) ? own : SuccessorOwnerOf(source, resolved, []);
    }

    // Depth first along the successor chains: each successor's own target, retired or live, before its successors'.
    private static TTarget? SuccessorOwnerOf(
        TSource source,
        Dictionary<TSource, TTarget> resolved,
        HashSet<TSource> visited)
    {
        if (!visited.Add(source))
            return null;

        foreach (var successor in EnumRetirements<TSource>.SuccessorsOf(source))
        {
            if (resolved.TryGetValue(successor, out var target))
                return target;

            if (SuccessorOwnerOf(successor, resolved, visited) is { } inherited)
                return inherited;
        }

        return null;
    }

    private static bool IsLive(TSource source)
    {
        return EnumRetirements<TSource>.CurrentOf(source).Contains(source);
    }

    private static ArgumentException Lacks<TEnum>(TEnum value, string parameter)
        where TEnum : struct, Enum
    {
        return new ArgumentException($"{typeof(TEnum).Name} has no member {value}.", parameter);
    }
}

internal sealed record RouteMapMaps<TSource, TTarget>(
    FrozenSet<TSource> SourceMembers,
    FrozenDictionary<TSource, TTarget> Targets,
    FrozenDictionary<TSource, TTarget> CurrentTargets,
    FrozenDictionary<TTarget, IReadOnlyList<TSource>> Sources,
    FrozenDictionary<TTarget, IReadOnlyList<string>> Routes)
    where TSource : struct, Enum
    where TTarget : struct, Enum;
