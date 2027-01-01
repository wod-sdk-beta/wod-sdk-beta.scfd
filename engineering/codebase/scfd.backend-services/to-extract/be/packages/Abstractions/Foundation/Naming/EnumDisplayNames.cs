using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;

namespace WoD.Sdk.Beta.Be.Foundation.Naming;

/// <summary>Reads the display names of the members of <typeparamref name="TEnum"/>.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
/// <typeparam name="TEnum">The enum type.</typeparam>
public static class EnumDisplayNames<TEnum> where TEnum : struct, Enum
{
    private static readonly (FrozenDictionary<TEnum, string> Declared, FrozenDictionary<TEnum, string> Resolved) Maps = Read();

    /// <summary>Returns the display name of <paramref name="value"/>.</summary>
    /// <param name="value">The enum value to name.</param>
    /// <returns>The declared name, else the humanized member name; the number for an undefined value.</returns>
    public static string Of(TEnum value)
    {
        return Maps.Resolved.TryGetValue(value, out var name) ? name : value.ToString();
    }

    /// <summary>Returns the name a member declares with <see cref="EnumDisplayNameAttribute"/>, when it declares one.</summary>
    /// <param name="value">The enum value to look up.</param>
    /// <param name="name">The declared display name; null when the member declares none.</param>
    /// <returns><see langword="true"/> only when the member carries the attribute with a non-blank name.</returns>
    public static bool TryGetDeclared(TEnum value, [NotNullWhen(true)] out string? name)
    {
        return Maps.Declared.TryGetValue(value, out name);
    }

    private static (FrozenDictionary<TEnum, string> Declared, FrozenDictionary<TEnum, string> Resolved) Read()
    {
        var declared = new Dictionary<TEnum, string>();
        var resolved = new Dictionary<TEnum, string>();

        foreach (var field in typeof(TEnum).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var value = (TEnum)Enum.ToObject(typeof(TEnum), field.GetRawConstantValue()!);
            var attribute = field.GetCustomAttribute<EnumDisplayNameAttribute>(inherit: false);

            if (attribute is not null && !string.IsNullOrWhiteSpace(attribute.Name))
                declared.TryAdd(value, attribute.Name);

            resolved.TryAdd(value, Humanize(field.Name));
        }

        foreach (var (value, name) in declared)
            resolved[value] = name;

        return (declared.ToFrozenDictionary(), resolved.ToFrozenDictionary());
    }

    private static string Humanize(string memberName)
    {
        var words = new List<string>();
        var start = 0;

        for (var i = 0; i <= memberName.Length; i++)
        {
            var atEnd = i == memberName.Length;
            if (!atEnd && memberName[i] != '_' && !IsWordStart(memberName, i, start))
                continue;

            if (i > start)
                words.Add(memberName[start..i]);

            start = atEnd || memberName[i] != '_' ? i : i + 1;
        }

        var builder = new StringBuilder(memberName.Length + words.Count);
        for (var w = 0; w < words.Count; w++)
        {
            if (w > 0)
                builder.Append(' ');

            var word = words[w];
            if (IsCapitalRun(word))
                builder.Append(word);
            else if (w == 0)
                builder.Append(char.ToUpperInvariant(word[0])).Append(word, 1, word.Length - 1);
            else
                builder.Append(word.ToLowerInvariant());
        }

        return builder.ToString();
    }

    // A capital starts a word after a lower-case letter or a digit, and at the last capital of a run that a lower-case letter follows (PCGames: PC, Games).
    private static bool IsWordStart(
        string name,
        int index,
        int wordStart)
    {
        if (index <= wordStart || !char.IsUpper(name[index]))
            return false;

        var previous = name[index - 1];
        if (char.IsLower(previous) || char.IsDigit(previous))
            return true;

        return char.IsUpper(previous) && index + 1 < name.Length && char.IsLower(name[index + 1]);
    }

    private static bool IsCapitalRun(string word)
    {
        return word.Length >= 2 && word.All(character => char.IsUpper(character) || char.IsDigit(character));
    }
}
