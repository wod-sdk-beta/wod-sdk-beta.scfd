using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Checks the map a target enum declares from a source enum.</summary>
public static class EnumMapChecks
{
    /// <summary>Checks that every source member is listed once, on one target member.</summary>
    /// <typeparam name="TSource">The enum mapped from.</typeparam>
    /// <typeparam name="TTarget">The enum mapped to, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
    /// <returns>One failure per source listed more than once, naming every target that lists it.</returns>
    public static IReadOnlyList<string> SourcesMappedOnce<TSource, TTarget>()
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        return EnumCheck.Collect(SourceFailures<TSource, TTarget>);
    }

    /// <summary>Checks that the map sits on the target's leaves only, each listing at least one source.</summary>
    /// <typeparam name="TSource">The enum mapped from.</typeparam>
    /// <typeparam name="TTarget">The tree enum mapped to, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
    /// <param name="wording">The words the messages name the sides by.</param>
    /// <returns>One failure per parent that maps and per leaf that maps nothing.</returns>
    public static IReadOnlyList<string> MappedOnLeavesOnly<TSource, TTarget>(EnumMapWording wording)
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(wording);

        return EnumCheck.Collect(() => LeafFailures<TSource, TTarget>(wording));
    }

    private static IEnumerable<string> LeafFailures<TSource, TTarget>(EnumMapWording wording)
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        var children = EnumTree<TTarget>.Children;
        var mappings = EnumMap<TSource, TTarget>.Sources;

        foreach (var member in EnumCheck.MembersOf<TTarget>())
        {
            var isParent = children[member].Any(child => !EqualityComparer<TTarget>.Default.Equals(child, member));
            var mapped = mappings.TryGetValue(member, out var sources);

            if (isParent && mapped)
                yield return $"Remove [MapsFrom] from {member}: it has children.";
            else if (!isParent && sources is not { Count: > 0 })
                yield return $"Give {wording.Target} leaf {member} a [MapsFrom] of 1+ members.";
        }
    }

    private static IEnumerable<string> SourceFailures<TSource, TTarget>()
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        var twice = EnumMap<TSource, TTarget>.Sources
            .SelectMany(row => row.Value.Select(source => (Target: row.Key, Source: source)))
            .GroupBy(pair => pair.Source)
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key);

        foreach (var group in twice)
        {
            var owners = EnumCheck.Names(group.Select(pair => pair.Target));

            yield return $"Name {typeof(TSource).Name}.{group.Key} in [MapsFrom] once, not by {typeof(TTarget).Name} members {owners}: a source maps to one target.";
        }
    }
}
