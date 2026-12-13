using System.Collections.Frozen;
using System.Reflection;

namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Reads the tree of an enum's members: parents, children, roots, depths and ancestors.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
/// <typeparam name="TEnum">The tree enum, whose members carry <see cref="ParentAttribute"/>.</typeparam>
public static class EnumTree<TEnum> where TEnum : struct, Enum
{
    private static readonly Lazy<TreeMaps<TEnum>> Maps = new(Read);

    /// <summary>Gets the parent each member names with <see cref="ParentAttribute"/>; a root is no key.</summary>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static FrozenDictionary<TEnum, TEnum> Parents => Maps.Value.Parents;

    /// <summary>Gets the children of every member, in declaration order; a leaf's list is empty.</summary>
    /// <remarks>A member that is its own parent is its own child.</remarks>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static FrozenDictionary<TEnum, IReadOnlyList<TEnum>> Children => Maps.Value.Children;

    /// <summary>Gets the members that carry no <see cref="ParentAttribute"/>, in declaration order.</summary>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static IReadOnlyList<TEnum> Roots => Maps.Value.Roots;

    /// <summary>Gets the parent of a member.</summary>
    /// <param name="value">The member.</param>
    /// <returns>The parent; null for a root.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static TEnum? ParentOf(TEnum value)
    {
        var maps = Maps.Value;

        if (!maps.Children.ContainsKey(value))
            throw Lacks(value);

        return maps.Parents.TryGetValue(value, out var parent) ? parent : null;
    }

    /// <summary>Lists the children of a member.</summary>
    /// <param name="value">The member.</param>
    /// <returns>The members that name it as their parent, in declaration order; empty for a leaf.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static IReadOnlyList<TEnum> ChildrenOf(TEnum value)
    {
        return Maps.Value.Children.TryGetValue(value, out var list) ? list : throw Lacks(value);
    }

    /// <summary>Tells whether a member is a leaf.</summary>
    /// <param name="value">The member.</param>
    /// <returns>True when no member names it as its parent.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static bool IsLeaf(TEnum value)
    {
        return ChildrenOf(value).Count == 0;
    }

    /// <summary>Gets the depth of a member: the number of its ancestors.</summary>
    /// <param name="value">The member.</param>
    /// <returns>0 for a root, 1 for its child, and so on; the count of <see cref="AncestorsOf"/>.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static int DepthOf(TEnum value)
    {
        return AncestorsOf(value).Count;
    }

    /// <summary>Lists the ancestors of a member.</summary>
    /// <param name="value">The member.</param>
    /// <returns>Its parent, that parent's parent and so on up to the root, nearest first; empty for a root.</returns>
    /// <exception cref="ArgumentException"><paramref name="value"/> is no member of the enum.</exception>
    /// <exception cref="InvalidOperationException">A <see cref="ParentAttribute"/> names no defined member.</exception>
    public static IReadOnlyList<TEnum> AncestorsOf(TEnum value)
    {
        return Maps.Value.Ancestors.TryGetValue(value, out var list) ? list : throw Lacks(value);
    }

    private static TreeMaps<TEnum> Read()
    {
        List<TEnum> members = [];
        HashSet<TEnum> seen = [];
        Dictionary<TEnum, TEnum> parents = [];

        foreach (var field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var member = (TEnum)Enum.ToObject(typeof(TEnum), field.GetRawConstantValue()!);

            if (!seen.Add(member))
                continue;

            members.Add(member);

            if (field.GetCustomAttribute<ParentAttribute>() is not { } declared)
                continue;

            if (declared.Parent is not TEnum parent || !Enum.IsDefined(parent))
                throw Undefined(member, declared.Parent);

            parents.Add(member, parent);
        }

        Dictionary<TEnum, List<TEnum>> children = members.ToDictionary(member => member, _ => new List<TEnum>());

        foreach (var member in members.Where(parents.ContainsKey))
            children[parents[member]].Add(member);

        return new TreeMaps<TEnum>(
            parents.ToFrozenDictionary(),
            children.ToFrozenDictionary(row => row.Key, row => (IReadOnlyList<TEnum>)row.Value.ToArray()),
            members.Where(member => !parents.ContainsKey(member)).ToArray(),
            members.ToFrozenDictionary(member => member, member => AncestorChain(member, parents)));
    }

    private static IReadOnlyList<TEnum> AncestorChain(TEnum member, Dictionary<TEnum, TEnum> parents)
    {
        List<TEnum> chain = [];
        HashSet<TEnum> seen = [member];

        var current = member;

        while (parents.TryGetValue(current, out var parent) && seen.Add(parent))
        {
            chain.Add(parent);
            current = parent;
        }

        return chain.ToArray();
    }

    private static InvalidOperationException Undefined(TEnum member, object argument)
    {
        var shown = argument is Enum named ? $"{named.GetType().Name} value {named}" : $"'{argument}'";

        return new InvalidOperationException(
            $"{typeof(TEnum).Name}.{member} has [Parent] with {shown}: name a defined member of the enum.");
    }

    private static ArgumentException Lacks(TEnum value)
    {
        return new ArgumentException($"{typeof(TEnum).Name} has no member {value}.", nameof(value));
    }
}

internal sealed record TreeMaps<TEnum>(
    FrozenDictionary<TEnum, TEnum> Parents,
    FrozenDictionary<TEnum, IReadOnlyList<TEnum>> Children,
    IReadOnlyList<TEnum> Roots,
    FrozenDictionary<TEnum, IReadOnlyList<TEnum>> Ancestors) where TEnum : struct, Enum;
