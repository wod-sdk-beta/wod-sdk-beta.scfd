using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Foundation.Identifiers;

/// <summary>Checks the text of a typed string key.</summary>
public static class StringKeys
{
    /// <summary>Checks whether a text is a well-formed key of type <typeparamref name="TKey"/>.</summary>
    /// <param name="value">The text to check.</param>
    /// <typeparam name="TKey">The key type, which declares the pattern and the longest length.</typeparam>
    /// <returns>Whether the text is non-empty, within the longest length and matches the pattern.</returns>
    public static bool IsValid<TKey>(string? value) where TKey : IStringKey<TKey>
    {
        return value is { Length: > 0 } && value.Length <= TKey.MaxLength && PatternOf<TKey>.Regex.IsMatch(value);
    }

    private static class PatternOf<TKey> where TKey : IStringKey<TKey>
    {
        internal static readonly Regex Regex = new(TKey.Pattern, RegexOptions.CultureInvariant);
    }
}
