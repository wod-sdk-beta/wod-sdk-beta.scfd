using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace WoD.Sdk.Beta.Be.Testing.Enums;

/// <summary>Checks the display names an enum declares.</summary>
public static class EnumDisplayNameChecks
{
    /// <summary>Checks that every member carries a non-blank <see cref="EnumDisplayNameAttribute"/>.</summary>
    /// <typeparam name="TEnum">The enum.</typeparam>
    /// <returns>One failure per member that declares no name, or a blank one.</returns>
    public static IReadOnlyList<string> Declared<TEnum>()
        where TEnum : struct, Enum
    {
        return EnumCheck.Collect(() => EnumCheck.MembersOf<TEnum>()
            .Where(member => !EnumDisplayNames<TEnum>.TryGetDeclared(member, out _))
            .Select(member => $"Give {typeof(TEnum).Name}.{member} an English name: [EnumDisplayName(\"Apartments\")], not blank."));
    }
}
