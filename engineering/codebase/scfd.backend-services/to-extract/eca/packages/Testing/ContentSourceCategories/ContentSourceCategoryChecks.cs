using System.Reflection;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Testing.Enums;

namespace WoD.Sdk.Beta.Be.Eca.Testing.ContentSourceCategories;

/// <summary>Checks the category rules of a content source's two category enums.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Testing/README.md</c>.</remarks>
public static class ContentSourceCategoryChecks
{
    /// <summary>Checks that every external member declares a route with <see cref="EnumRouteAttribute"/>.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <returns>One failure per external member that carries no route.</returns>
    public static IReadOnlyList<string> ExternalRoutesDeclared<TExternal>()
        where TExternal : struct, Enum
    {
        return EnumCheck.Collect(() => EnumCheck.MembersOf<TExternal>()
            .Where(member => !EnumRoutes<TExternal>.Routes.ContainsKey(member))
            .Select(member => $"Give external category {member} a route: [EnumRoute(\"/section/\")]."));
    }

    /// <summary>Checks that the external enum declares the content source category route pattern.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <returns>One failure when the enum declares no pattern or another one.</returns>
    public static IReadOnlyList<string> ExternalRoutePatternIsEcas<TExternal>()
        where TExternal : struct, Enum
    {
        return EnumCheck.Collect(PatternFailures<TExternal>);
    }

    /// <summary>Checks that the map sits on the internal leaves only, each carrying at least one source.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <typeparam name="TInternal">The source's internal enum.</typeparam>
    /// <returns>One failure per parent that maps and per leaf that maps nothing.</returns>
    public static IReadOnlyList<string> MappingOnLeavesOnly<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        return EnumCheck.Collect(LeafFailures<TExternal, TInternal>);
    }

    /// <summary>Checks that no mapped external nests, by its route, under another mapped external.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <typeparam name="TInternal">The source's internal enum.</typeparam>
    /// <returns>One failure per mapped external under a mapped ancestor.</returns>
    public static IReadOnlyList<string> MappedExternalsNotNested<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        return EnumCheck.Collect(NestingFailures<TExternal, TInternal>);
    }

    /// <summary>Checks that every external leaf is mapped, under a mapped external, or retired by a successor.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <typeparam name="TInternal">The source's internal enum.</typeparam>
    /// <returns>One failure per uncovered external leaf; a leaf retired with no successor still needs coverage.</returns>
    public static IReadOnlyList<string> ExternalLeavesCovered<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        return EnumCheck.Collect(CoverageFailures<TExternal, TInternal>);
    }

    /// <summary>Checks that the internal tree has two levels: a parent is a top category.</summary>
    /// <typeparam name="TInternal">The source's internal enum.</typeparam>
    /// <returns>One failure per member whose parent has a parent.</returns>
    public static IReadOnlyList<string> InternalDepthTwo<TInternal>()
        where TInternal : struct, Enum
    {
        return EnumCheck.Collect(DepthFailures<TInternal>);
    }

    /// <summary>Checks that no external member carries <c>[Parent]</c> or <c>[MapsFrom]</c>.</summary>
    /// <typeparam name="TExternal">The source's external enum.</typeparam>
    /// <returns>One failure per misplaced attribute.</returns>
    public static IReadOnlyList<string> ExternalAttributesPlaced<TExternal>()
        where TExternal : struct, Enum
    {
        return EnumCheck.Collect(() => Misplaced<TExternal>("external", typeof(ParentAttribute), typeof(MapsFromAttribute)));
    }

    /// <summary>Checks that no internal member carries <c>[EnumRoute]</c>, <c>[Retired]</c> or <c>[RetiredBy]</c>.</summary>
    /// <typeparam name="TInternal">The source's internal enum.</typeparam>
    /// <returns>One failure per misplaced attribute.</returns>
    public static IReadOnlyList<string> InternalAttributesPlaced<TInternal>()
        where TInternal : struct, Enum
    {
        return EnumCheck.Collect(() => Misplaced<TInternal>("internal", typeof(EnumRouteAttribute), typeof(RetiredAttribute), typeof(RetiredByAttribute)));
    }

    /// <summary>Checks that every member of a category enum has a value of its own.</summary>
    /// <typeparam name="TEnum">The source's external or internal enum.</typeparam>
    /// <returns>One failure per value that several members share, naming them.</returns>
    public static IReadOnlyList<string> MemberValuesDistinct<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(() => typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static)
            .GroupBy(field => field.GetRawConstantValue())
            .Where(group => group.Count() > 1)
            .Select(group => $"{typeof(TEnum).Name} members {EnumCheck.Names(group.Select(field => field.Name))} share one value: give each member a value of its own."));
    }

    private static IEnumerable<string> PatternFailures<TExternal>()
        where TExternal : struct, Enum
    {
        var pattern = EnumRoutes<TExternal>.Pattern;
        var name = typeof(TExternal).Name;

        if (pattern is null)
            yield return $"Give external category enum {name} [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]: it declares no route pattern.";
        else if (!string.Equals(pattern, ContentSourceCategoryConstants.RoutePattern, StringComparison.Ordinal))
            yield return $"Give external category enum {name} [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)], not '{pattern}': a registration does not change ECA's route format.";
    }

    private static IEnumerable<string> LeafFailures<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        var children = EnumTree<TInternal>.Children;
        var mappings = EnumMap<TExternal, TInternal>.Sources;

        foreach (var category in EnumCheck.MembersOf<TInternal>())
        {
            var isParent = children[category].Any(child => !Same(child, category));
            var mapped = mappings.TryGetValue(category, out var merged);

            if (isParent && mapped)
                yield return $"Remove [MapsFrom] from {category}: it has children.";
            else if (!isParent && merged is not { Count: > 0 })
                yield return $"Give internal leaf {category} a [MapsFrom] of 1+ members.";
        }
    }

    private static IEnumerable<string> NestingFailures<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        var paths = PathsOf<TExternal>();
        var mappedByPath = MappedExternals<TExternal, TInternal>()
            .Distinct()
            .Where(paths.ContainsKey)
            .GroupBy(external => paths[external])
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        foreach (var (path, external) in mappedByPath)
        {
            if (AncestorsOf<TExternal>(path).FirstOrDefault(mappedByPath.ContainsKey) is not { } above)
                continue;

            yield return $"Name {external} or {mappedByPath[above]} in [MapsFrom], not both: one nests in the other.";
        }
    }

    private static IEnumerable<string> CoverageFailures<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        var paths = PathsOf<TExternal>();
        var mappedPaths = MappedExternals<TExternal, TInternal>()
            .Where(paths.ContainsKey)
            .Select(external => paths[external])
            .ToHashSet(StringComparer.Ordinal);
        var parentPaths = paths.Values.SelectMany(AncestorsOf<TExternal>).ToHashSet(StringComparer.Ordinal);
        var successors = EnumRetirements<TExternal>.Successors;
        var retired = EnumRetirements<TExternal>.Retired;

        foreach (var (external, path) in paths.Where(declared => !parentPaths.Contains(declared.Value)).OrderBy(declared => declared.Key))
        {
            if (mappedPaths.Contains(path) || AncestorsOf<TExternal>(path).Any(mappedPaths.Contains) || successors.ContainsKey(external))
                continue;

            yield return retired.Contains(external)
                ? $"Name dropped external leaf {external}, or a category above it, in a [MapsFrom]: its stored rows resolve through its own mapping. Or replace its [Retired] with a [RetiredBy] naming its successor."
                : $"Name external leaf {external}, or a category above it, in a [MapsFrom].";
        }
    }

    private static IEnumerable<string> DepthFailures<TInternal>()
        where TInternal : struct, Enum
    {
        var parents = EnumTree<TInternal>.Parents;

        // A self parent or a parent loop is ParentsValid's to report: depth is judged on the healthy chains.
        var broken = parents.Where(row => Same(row.Key, row.Value)).Select(row => row.Key)
            .Concat(EnumTreeChecks.ParentLoopsOf<TInternal>().SelectMany(loop => loop))
            .ToHashSet();

        foreach (var member in EnumCheck.MembersOf<TInternal>().Where(parents.ContainsKey))
        {
            var parent = parents[member];

            if (broken.Contains(member) || broken.Contains(parent) || !parents.TryGetValue(parent, out var grandparent))
                continue;

            yield return $"Point the [Parent] of {member} at a top category: its parent {parent} is a child of {grandparent}, and an internal tree has two levels.";
        }
    }

    private static IEnumerable<string> Misplaced<TEnum>(string kind, params Type[] attributes)
        where TEnum : struct, Enum
    {
        foreach (var field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            foreach (var attribute in attributes.Where(attribute => field.IsDefined(attribute, inherit: false)))
            {
                var shown = attribute.Name[..^"Attribute".Length];

                yield return $"{typeof(TEnum).Name}.{field.Name} is a member of the {kind} enum: remove [{shown}] from it.";
            }
        }
    }

    private static IEnumerable<TExternal> MappedExternals<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        return EnumMap<TExternal, TInternal>.Sources.SelectMany(row => row.Value);
    }

    private static Dictionary<TExternal, string> PathsOf<TExternal>()
        where TExternal : struct, Enum
    {
        return EnumRoutes<TExternal>.Routes
            .Where(row => Regex.IsMatch(row.Value, ContentSourceCategoryConstants.RoutePattern, RegexOptions.CultureInvariant))
            .ToDictionary(row => row.Key, row => row.Value);
    }

    /// <summary>Lists the declared routes a route nests under, nearest first.</summary>
    private static IEnumerable<string> AncestorsOf<TExternal>(string route)
        where TExternal : struct, Enum
    {
        if (!EnumRoutes<TExternal>.TryFind(route, out var member))
            yield break;

        for (var above = EnumRoutes<TExternal>.ParentOf(member); above is { } ancestor; above = EnumRoutes<TExternal>.ParentOf(ancestor))
            yield return EnumRoutes<TExternal>.Routes[ancestor];
    }

    private static bool Same<TEnum>(TEnum left, TEnum right)
        where TEnum : struct, Enum
    {
        return EqualityComparer<TEnum>.Default.Equals(left, right);
    }
}
