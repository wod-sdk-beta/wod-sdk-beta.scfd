using System.Collections.Frozen;
using System.Reflection;

namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Reads which members of an append-only enum are retired, and what replaces them.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
/// <typeparam name="TEnum">The append-only enum, marked <see cref="AppendOnlyAttribute"/>.</typeparam>
public static class EnumRetirements<TEnum> where TEnum : struct, Enum
{
    private static readonly Lazy<RetirementMaps<TEnum>> Maps = new(Read);

    /// <summary>Gets the members that carry <see cref="RetiredAttribute"/>: dropped, with nothing in their place.</summary>
    /// <remarks>A member retired by a successor is in <see cref="Successors"/>, not here.</remarks>
    /// <exception cref="InvalidOperationException">A <see cref="RetiredByAttribute"/> names no defined member.</exception>
    public static FrozenSet<TEnum> Retired => Maps.Value.Retired;

    /// <summary>Gets the successors each member names, as written: in order, duplicates kept.</summary>
    /// <exception cref="InvalidOperationException">A <see cref="RetiredByAttribute"/> names no defined member.</exception>
    public static FrozenDictionary<TEnum, IReadOnlyList<TEnum>> Successors => Maps.Value.Successors;

    /// <summary>Tells whether a member is retired.</summary>
    /// <param name="value">The member.</param>
    /// <returns>True for a member that carries <see cref="RetiredAttribute"/> or <see cref="RetiredByAttribute"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="RetiredByAttribute"/> names no defined member.</exception>
    public static bool IsRetired(TEnum value)
    {
        var maps = Maps.Value;

        return maps.Currents.ContainsKey(value) ? maps.AllRetired.Contains(value) : throw Lacks(value);
    }

    /// <summary>Lists the members that directly replace a retired member.</summary>
    /// <param name="value">The member.</param>
    /// <returns>The successors, in declaration order; empty for a live or a dropped member.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="RetiredByAttribute"/> names no defined member.</exception>
    public static IReadOnlyList<TEnum> SuccessorsOf(TEnum value)
    {
        var maps = Maps.Value;

        if (!maps.Currents.ContainsKey(value))
            throw Lacks(value);

        return maps.Successors.TryGetValue(value, out var list) ? list : [];
    }

    /// <summary>Lists the live members a member stands for now.</summary>
    /// <param name="value">The member.</param>
    /// <returns>The member when live, else the live members its chains end at; empty when all are dropped.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="RetiredByAttribute"/> names no defined member.</exception>
    public static IReadOnlyList<TEnum> CurrentOf(TEnum value)
    {
        return Maps.Value.Currents.TryGetValue(value, out var list) ? list : throw Lacks(value);
    }

    private static RetirementMaps<TEnum> Read()
    {
        List<TEnum> members = [];
        HashSet<TEnum> seen = [];
        HashSet<TEnum> retired = [];
        Dictionary<TEnum, List<TEnum>> successors = [];

        foreach (var field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var member = (TEnum)Enum.ToObject(typeof(TEnum), field.GetRawConstantValue()!);

            if (!seen.Add(member))
                continue;

            members.Add(member);

            if (field.GetCustomAttribute<RetiredAttribute>() is not null)
                retired.Add(member);

            List<TEnum> named = [];

            foreach (var retiredBy in field.GetCustomAttributes<RetiredByAttribute>())
            {
                if (retiredBy.Successor is not TEnum successor || !Enum.IsDefined(successor))
                    throw Undefined(member, retiredBy.Successor);

                named.Add(successor);
            }

            if (named.Count > 0)
                successors.Add(member, named);
        }

        HashSet<TEnum> allRetired = [.. retired, .. successors.Keys];
        Dictionary<TEnum, IReadOnlyList<TEnum>> currents = [];

        foreach (var member in members)
            currents.Add(member, LiveEndsOf(member, allRetired, successors));

        return new RetirementMaps<TEnum>(
            retired.ToFrozenSet(),
            allRetired.ToFrozenSet(),
            successors.ToFrozenDictionary(row => row.Key, row => (IReadOnlyList<TEnum>)row.Value.ToArray()),
            currents.ToFrozenDictionary());
    }

    private static IReadOnlyList<TEnum> LiveEndsOf(
        TEnum member,
        HashSet<TEnum> allRetired,
        Dictionary<TEnum, List<TEnum>> successors)
    {
        List<TEnum> live = [];

        CollectLive(member, allRetired, successors, [], live);

        return live.ToArray();
    }

    private static void CollectLive(
        TEnum member,
        HashSet<TEnum> allRetired,
        Dictionary<TEnum, List<TEnum>> successors,
        HashSet<TEnum> visited,
        List<TEnum> live)
    {
        if (!visited.Add(member))
            return;

        if (!allRetired.Contains(member))
        {
            live.Add(member);

            return;
        }

        if (!successors.TryGetValue(member, out var next))
            return;

        foreach (var successor in next)
            CollectLive(successor, allRetired, successors, visited, live);
    }

    private static InvalidOperationException Undefined(TEnum member, object argument)
    {
        var shown = argument is Enum named ? $"{named.GetType().Name} value {named}" : $"'{argument}'";

        return new InvalidOperationException(
            $"{typeof(TEnum).Name}.{member} has [RetiredBy] with {shown}: name a defined member of the enum.");
    }

    private static ArgumentException Lacks(TEnum value)
    {
        return new ArgumentException($"{typeof(TEnum).Name} has no member {value}.", nameof(value));
    }
}

internal sealed record RetirementMaps<TEnum>(
    FrozenSet<TEnum> Retired,
    FrozenSet<TEnum> AllRetired,
    FrozenDictionary<TEnum, IReadOnlyList<TEnum>> Successors,
    FrozenDictionary<TEnum, IReadOnlyList<TEnum>> Currents) where TEnum : struct, Enum;
