using System.Collections.Frozen;

namespace WoD.Sdk.Beta.Be.Foundation.Naming;

/// <summary>Reads the snake_case name of each member of an enum, the key a store writes for it.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
/// <typeparam name="TEnum">The enum.</typeparam>
public static class EnumSnakeCaseNames<TEnum> where TEnum : struct, Enum
{
    private static readonly Lazy<FrozenDictionary<TEnum, string>> ByMember = new(Read);
    private static readonly Lazy<FrozenDictionary<string, TEnum>> ByName = new(ReadMembers);

    /// <summary>Gets the snake_case name of each member value; two members that share a value give it once.</summary>
    public static FrozenDictionary<TEnum, string> Names => ByMember.Value;

    /// <summary>Gets the member at each snake_case name; ordinal keys.</summary>
    /// <exception cref="InvalidOperationException">Two members share one snake_case name.</exception>
    public static FrozenDictionary<string, TEnum> Members => ByName.Value;

    private static FrozenDictionary<TEnum, string> Read()
    {
        return Enum.GetValues<TEnum>().Distinct().ToFrozenDictionary(value => value, value => SnakeCaseNames.Of(value.ToString()));
    }

    private static FrozenDictionary<string, TEnum> ReadMembers()
    {
        var shared = Names.GroupBy(row => row.Value, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1);

        if (shared is not null)
        {
            throw new InvalidOperationException(
                $"{typeof(TEnum).Name} members {string.Join(", ", shared.Select(row => row.Key).Order())} share the snake_case name {shared.Key}: rename one.");
        }

        return Names.ToFrozenDictionary(row => row.Value, row => row.Key, StringComparer.Ordinal);
    }
}
