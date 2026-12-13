using System.Reflection;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Checks the members an enum declares: their values, their stored names and their attributes.</summary>
public static class EnumMemberChecks
{
    /// <summary>Checks that every member has a value of its own.</summary>
    /// <typeparam name="TEnum">The enum.</typeparam>
    /// <returns>One failure per value that several members share, naming them.</returns>
    public static IReadOnlyList<string> ValuesDistinct<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(() => FieldsOf<TEnum>()
            .GroupBy(field => field.GetRawConstantValue())
            .Where(group => group.Count() > 1)
            .Select(group => $"{typeof(TEnum).Name} members {EnumCheck.Names(group.Select(field => field.Name))} share one value: give each member a value of its own."));
    }

    /// <summary>Checks that no two members share a snake_case name, the key a store writes for a member.</summary>
    /// <typeparam name="TEnum">The enum.</typeparam>
    /// <returns>One failure per snake_case name that several members share, naming them.</returns>
    public static IReadOnlyList<string> SnakeCaseNamesDistinct<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(() => EnumSnakeCaseNames<TEnum>.Names
            .GroupBy(row => row.Value, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{typeof(TEnum).Name} members {EnumCheck.Names(group.Select(row => row.Key).Order())} share the snake_case name {group.Key}: rename one, since a store keys each member by it."));
    }

    /// <summary>Checks that no member carries any of the given attributes.</summary>
    /// <typeparam name="TEnum">The enum.</typeparam>
    /// <param name="side">The enum's side, for the message, such as <c>external</c>.</param>
    /// <param name="attributes">The attribute types that belong to the other side.</param>
    /// <returns>One failure per attribute a member carries.</returns>
    public static IReadOnlyList<string> AttributesAbsent<TEnum>(string side, IEnumerable<Type> attributes)
        where TEnum : struct, Enum
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(side);
        ArgumentNullException.ThrowIfNull(attributes);

        Type[] absent = [.. attributes];

        return EnumCheck.Collect(() =>
            from field in FieldsOf<TEnum>()
            from attribute in absent
            where field.IsDefined(attribute, inherit: false)
            select $"{typeof(TEnum).Name}.{field.Name} is a member of the {side} enum: remove [{attribute.Name[..^"Attribute".Length]}] from it.");
    }

    private static FieldInfo[] FieldsOf<TEnum>()
        where TEnum : struct, Enum
    {
        return typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static);
    }
}
