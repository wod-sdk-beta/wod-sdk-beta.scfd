using WoD.Sdk.Beta.Be.Foundation.Enums;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Checks the tree a tree enum declares.</summary>
public static class EnumTreeChecks
{
    /// <summary>Checks that every parent is a defined member, never the member itself, and no chain loops.</summary>
    /// <typeparam name="TEnum">The tree enum.</typeparam>
    /// <returns>One failure per member that is its own parent and one per parent loop.</returns>
    public static IReadOnlyList<string> ParentsValid<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(ParentFailures<TEnum>);
    }

    /// <summary>Lists the parent loops of a tree enum, each as its members in walk order.</summary>
    /// <typeparam name="TEnum">The tree enum.</typeparam>
    /// <returns>The loops; empty for a sound tree.</returns>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static IReadOnlyList<IReadOnlyList<TEnum>> ParentLoopsOf<TEnum>()
        where TEnum : struct, Enum
    {
        var parents = EnumTree<TEnum>.Parents;
        var walked = new HashSet<TEnum>();
        List<IReadOnlyList<TEnum>> loops = [];

        foreach (var start in EnumCheck.MembersOf<TEnum>().Where(parents.ContainsKey))
        {
            var path = new List<TEnum>();
            var node = start;

            while (walked.Add(node))
            {
                path.Add(node);

                if (!parents.TryGetValue(node, out var next) || EqualityComparer<TEnum>.Default.Equals(next, node))
                {
                    node = default;
                    path.Clear();
                    break;
                }

                node = next;
            }

            if (path.IndexOf(node) is var at and >= 0)
                loops.Add(path[at..]);
        }

        return loops;
    }

    /// <summary>Checks that the tree is at most a given number of levels deep.</summary>
    /// <typeparam name="TEnum">The tree enum.</typeparam>
    /// <param name="maxLevels">The most levels the tree may have; a tree of roots alone has one.</param>
    /// <param name="treeLabel">What the tree is, for the message, such as <c>internal</c>.</param>
    /// <returns>One failure per member deeper than the limit; self parents and loops are left to ParentsValid.</returns>
    public static IReadOnlyList<string> DepthAtMost<TEnum>(int maxLevels, string treeLabel)
        where TEnum : struct, Enum
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLevels, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(treeLabel);

        return EnumCheck.Collect(() => DepthFailures<TEnum>(maxLevels, treeLabel));
    }

    private static IEnumerable<string> DepthFailures<TEnum>(int maxLevels, string treeLabel)
        where TEnum : struct, Enum
    {
        var parents = EnumTree<TEnum>.Parents;
        var broken = parents.Where(row => EqualityComparer<TEnum>.Default.Equals(row.Key, row.Value)).Select(row => row.Key)
            .Concat(ParentLoopsOf<TEnum>().SelectMany(loop => loop))
            .ToHashSet();

        foreach (var member in EnumCheck.MembersOf<TEnum>())
        {
            List<TEnum> above = [];

            for (var node = member; parents.TryGetValue(node, out var parent) && !broken.Contains(node); node = parent)
                above.Add(parent);

            if (broken.Overlaps([member, .. above]) || above.Count < maxLevels)
                continue;

            yield return $"Point the [Parent] of {member} at a shallower member: it sits under {EnumCheck.Names(above)}, {above.Count + 1} levels deep, and the {treeLabel} tree has at most {maxLevels} levels.";
        }
    }

    private static IEnumerable<string> ParentFailures<TEnum>()
        where TEnum : struct, Enum
    {
        var parents = EnumTree<TEnum>.Parents;
        var name = typeof(TEnum).Name;

        foreach (var member in EnumCheck.MembersOf<TEnum>().Where(member => parents.TryGetValue(member, out var parent) && EqualityComparer<TEnum>.Default.Equals(parent, member)))
            yield return $"Give {name}.{member} another [Parent]: it is its own.";

        foreach (var loop in ParentLoopsOf<TEnum>())
            yield return $"Break the [Parent] loop of {name} members {EnumCheck.Names(loop)}: a tree has a root.";
    }
}
