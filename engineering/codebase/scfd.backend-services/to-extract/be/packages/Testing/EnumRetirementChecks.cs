using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Checks the retirements an append-only enum declares.</summary>
public static class EnumRetirementChecks
{
    /// <summary>Checks that no member carries both <c>[Retired]</c> and <c>[RetiredBy]</c>.</summary>
    /// <typeparam name="TEnum">The append-only enum.</typeparam>
    /// <returns>One failure per member that carries both.</returns>
    public static IReadOnlyList<string> RetiredOnce<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(() => EnumCheck.MembersOf<TEnum>()
            .Where(member => EnumRetirements<TEnum>.Retired.Contains(member) && EnumRetirements<TEnum>.Successors.ContainsKey(member))
            .Select(member => $"Give {typeof(TEnum).Name}.{member} one of [Retired] and [RetiredBy], not both: [RetiredBy] implies retired."));
    }

    /// <summary>Checks that every successor is a defined member, never the member itself, and no chain loops.</summary>
    /// <typeparam name="TEnum">The append-only enum.</typeparam>
    /// <returns>One failure per member retired by itself and one per successor loop.</returns>
    public static IReadOnlyList<string> SuccessorsValid<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(SuccessorFailures<TEnum>);
    }

    private static IEnumerable<string> SuccessorFailures<TEnum>()
        where TEnum : struct, Enum
    {
        var successors = EnumRetirements<TEnum>.Successors;
        var name = typeof(TEnum).Name;

        foreach (var member in EnumCheck.MembersOf<TEnum>().Where(member => successors.TryGetValue(member, out var named) && named.Contains(member)))
            yield return $"Name another successor in the [RetiredBy] of {name}.{member}: it names itself.";

        foreach (var loop in SuccessorLoopsOf(successors))
            yield return $"Break the [RetiredBy] loop of {name} members {EnumCheck.Names(loop)}: a retired member's chain ends at a live member.";
    }

    private static List<List<TEnum>> SuccessorLoopsOf<TEnum>(IReadOnlyDictionary<TEnum, IReadOnlyList<TEnum>> successors)
        where TEnum : struct, Enum
    {
        List<List<TEnum>> loops = [];
        HashSet<TEnum> finished = [];

        foreach (var start in EnumCheck.MembersOf<TEnum>().Where(successors.ContainsKey))
            WalkSuccessors(start, successors, [], finished, loops);

        return loops;
    }

    private static void WalkSuccessors<TEnum>(
        TEnum node,
        IReadOnlyDictionary<TEnum, IReadOnlyList<TEnum>> successors,
        List<TEnum> path,
        HashSet<TEnum> finished,
        List<List<TEnum>> loops)
        where TEnum : struct, Enum
    {
        if (path.IndexOf(node) is var at and >= 0)
        {
            // A member naming itself is a loop of one: the self rule reports it.
            if (path.Count - at > 1)
                loops.Add(path[at..]);

            return;
        }

        if (finished.Contains(node) || !successors.TryGetValue(node, out var next))
            return;

        path.Add(node);

        foreach (var successor in next)
            WalkSuccessors(successor, successors, path, finished, loops);

        path.RemoveAt(path.Count - 1);
        finished.Add(node);
    }
}
