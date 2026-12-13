using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Checks how a routed source enum maps onto a target enum: nesting, collection and classification.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Testing/README.md</c>.</remarks>
public static class EnumRouteMapChecks
{
    /// <summary>Checks that no mapped source nests, by its route, under another mapped source.</summary>
    /// <typeparam name="TSource">The routed source enum.</typeparam>
    /// <typeparam name="TTarget">The enum mapped to, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
    /// <returns>One failure per mapped source under a mapped route ancestor.</returns>
    public static IReadOnlyList<string> MappedSourcesNotNested<TSource, TTarget>()
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        return EnumCheck.Collect(NestingFailures<TSource, TTarget>);
    }

    /// <summary>Checks that every live source leaf sits under one live mapped route: itself or a route ancestor.</summary>
    /// <typeparam name="TSource">The routed source enum.</typeparam>
    /// <typeparam name="TTarget">The enum mapped to, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
    /// <param name="wording">The words the messages name the sides by.</param>
    /// <returns>One failure per live source leaf that collection would never walk.</returns>
    public static IReadOnlyList<string> LiveSourceLeavesCollected<TSource, TTarget>(EnumMapWording wording)
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(wording);

        return EnumCheck.Collect(() => CollectionFailures<TSource, TTarget>(wording));
    }

    /// <summary>Checks that every source leaf, live or retired, resolves to a target now.</summary>
    /// <typeparam name="TSource">The routed source enum.</typeparam>
    /// <typeparam name="TTarget">The enum mapped to, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
    /// <param name="wording">The words the messages name the sides by.</param>
    /// <returns>One failure per source leaf <see cref="EnumRouteMap{TSource,TTarget}.CurrentTargetOf"/> leaves null.</returns>
    public static IReadOnlyList<string> SourceLeavesClassified<TSource, TTarget>(EnumMapWording wording)
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(wording);

        return EnumCheck.Collect(() => ClassificationFailures<TSource, TTarget>(wording));
    }

    private static IEnumerable<string> NestingFailures<TSource, TTarget>()
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        var mapped = EnumMap<TSource, TTarget>.Targets;

        foreach (var source in mapped.Keys.Where(EnumRoutes<TSource>.Routes.ContainsKey).Order())
        {
            if (AncestorsOf(source).Where(mapped.ContainsKey).Select(member => (TSource?)member).FirstOrDefault() is not { } above)
                continue;

            yield return $"Name {source} or {above} in [MapsFrom], not both: one nests in the other.";
        }
    }

    private static IEnumerable<string> CollectionFailures<TSource, TTarget>(EnumMapWording wording)
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        var mapped = EnumMap<TSource, TTarget>.Targets;

        foreach (var leaf in LeavesOf<TSource>().Where(leaf => !EnumRetirements<TSource>.IsRetired(leaf)))
        {
            TSource[] covering = [.. new[] { leaf }.Concat(AncestorsOf(leaf)).Where(mapped.ContainsKey)];

            if (covering.Any(member => !EnumRetirements<TSource>.IsRetired(member)))
                continue;

            yield return covering.Length > 0
                ? $"Name {wording.Source} leaf {leaf}, or a live {wording.Member} above it, in a [MapsFrom]: {covering[0]} is retired, and collection walks live routes only."
                : $"Name {wording.Source} leaf {leaf}, or a {wording.Member} above it, in a [MapsFrom].";
        }
    }

    private static IEnumerable<string> ClassificationFailures<TSource, TTarget>(EnumMapWording wording)
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        foreach (var leaf in LeavesOf<TSource>().Where(leaf => EnumRouteMap<TSource, TTarget>.CurrentTargetOf(leaf) is null))
        {
            if (!EnumRetirements<TSource>.IsRetired(leaf))
                yield return $"Name {wording.Source} leaf {leaf}, or a {wording.Member} above it, in a [MapsFrom]: it classifies to no {wording.Target} {wording.Member}.";
            else if (EnumRetirements<TSource>.SuccessorsOf(leaf).Count == 0)
                yield return $"Name dropped {wording.Source} leaf {leaf}, or a {wording.Member} above it, in a [MapsFrom]: its stored rows resolve through its own mapping. Or replace its [Retired] with a [RetiredBy] naming its successor.";
            else
                yield return $"Name retired {wording.Source} leaf {leaf}, a {wording.Member} above it or one of its successors in a [MapsFrom]: its stored rows resolve to none.";
        }
    }

    private static IEnumerable<TSource> LeavesOf<TSource>()
        where TSource : struct, Enum
    {
        var children = EnumRoutes<TSource>.Children;

        return EnumCheck.MembersOf<TSource>().Where(member => children.TryGetValue(member, out var below) && below.Count == 0);
    }

    /// <summary>Lists the members a member's route nests under, nearest first.</summary>
    private static IEnumerable<TSource> AncestorsOf<TSource>(TSource member)
        where TSource : struct, Enum
    {
        for (var above = EnumRoutes<TSource>.ParentOf(member); above is { } ancestor; above = EnumRoutes<TSource>.ParentOf(ancestor))
            yield return ancestor;
    }
}
