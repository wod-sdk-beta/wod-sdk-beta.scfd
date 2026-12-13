using System.Collections.Frozen;
using System.Reflection;

namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Reads the map between the members of a source enum and the target members that list them.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
/// <typeparam name="TSource">The enum mapped from, such as a provider's code set.</typeparam>
/// <typeparam name="TTarget">The enum mapped to, whose members carry <see cref="MapsFromAttribute"/>.</typeparam>
public static class EnumMap<TSource, TTarget>
    where TSource : struct, Enum
    where TTarget : struct, Enum
{
    private static readonly Lazy<MapMaps<TSource, TTarget>> Maps = new(Read);

    /// <summary>Gets the sources each target member lists, as written: in order, duplicates kept.</summary>
    /// <exception cref="InvalidOperationException">A <see cref="MapsFromAttribute"/> names no defined source.</exception>
    public static FrozenDictionary<TTarget, IReadOnlyList<TSource>> Sources => Maps.Value.Sources;

    /// <summary>Gets the target each listed source member maps to: the first declared target that lists it.</summary>
    /// <remarks>A source no target lists is no key.</remarks>
    /// <exception cref="InvalidOperationException">A <see cref="MapsFromAttribute"/> names no defined source.</exception>
    public static FrozenDictionary<TSource, TTarget> Targets => Maps.Value.Targets;

    /// <summary>Lists the source members a target member maps from.</summary>
    /// <param name="target">The target member.</param>
    /// <returns>The sources its <see cref="MapsFromAttribute"/> lists, as written; empty when it carries none.</returns>
    /// <exception cref="ArgumentException"><paramref name="target"/> is no member of the target enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="MapsFromAttribute"/> names no defined source.</exception>
    public static IReadOnlyList<TSource> SourcesOf(TTarget target)
    {
        var maps = Maps.Value;

        if (!maps.TargetMembers.Contains(target))
            throw Lacks(target, nameof(target));

        return maps.Sources.TryGetValue(target, out var list) ? list : [];
    }

    /// <summary>Gets the target member a source member is directly listed on.</summary>
    /// <param name="source">The source member.</param>
    /// <returns>The first declared target whose <see cref="MapsFromAttribute"/> lists it; null when no target does.</returns>
    /// <exception cref="ArgumentException"><paramref name="source"/> is no member of the source enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="MapsFromAttribute"/> names no defined source.</exception>
    public static TTarget? TargetOf(TSource source)
    {
        var maps = Maps.Value;

        if (!maps.SourceMembers.Contains(source))
            throw Lacks(source, nameof(source));

        return maps.Targets.TryGetValue(source, out var target) ? target : null;
    }

    private static MapMaps<TSource, TTarget> Read()
    {
        HashSet<TTarget> seen = [];
        Dictionary<TTarget, IReadOnlyList<TSource>> sources = [];
        Dictionary<TSource, TTarget> targets = [];

        foreach (var field in typeof(TTarget).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var member = (TTarget)Enum.ToObject(typeof(TTarget), field.GetRawConstantValue()!);

            if (!seen.Add(member) || field.GetCustomAttribute<MapsFromAttribute>() is not { } declared)
                continue;

            List<TSource> listed = [];

            foreach (var argument in declared.Sources)
            {
                if (argument is not TSource source || !Enum.IsDefined(source))
                    throw Undefined(member, argument);

                listed.Add(source);
                targets.TryAdd(source, member);
            }

            sources.Add(member, listed.ToArray());
        }

        return new MapMaps<TSource, TTarget>(
            seen.ToFrozenSet(),
            Enum.GetValues<TSource>().ToFrozenSet(),
            sources.ToFrozenDictionary(),
            targets.ToFrozenDictionary());
    }

    private static InvalidOperationException Undefined(TTarget member, object argument)
    {
        var shown = argument is Enum named ? $"{named.GetType().Name} value {named}" : $"'{argument}'";

        return new InvalidOperationException(
            $"{typeof(TTarget).Name}.{member} has [MapsFrom] with {shown}: name a defined member of {typeof(TSource).Name}.");
    }

    private static ArgumentException Lacks<TEnum>(TEnum value, string parameter)
        where TEnum : struct, Enum
    {
        return new ArgumentException($"{typeof(TEnum).Name} has no member {value}.", parameter);
    }
}

internal sealed record MapMaps<TSource, TTarget>(
    FrozenSet<TTarget> TargetMembers,
    FrozenSet<TSource> SourceMembers,
    FrozenDictionary<TTarget, IReadOnlyList<TSource>> Sources,
    FrozenDictionary<TSource, TTarget> Targets)
    where TSource : struct, Enum
    where TTarget : struct, Enum;
