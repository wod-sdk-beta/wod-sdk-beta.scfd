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
