using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

/// <summary>Normalizes the labels a source states, such as an attribute name or a currency word.</summary>
public static partial class SourceLabels
{
    /// <summary>Normalizes a label for comparison: trimmed, lowercased, single-spaced.</summary>
    /// <param name="value">The label.</param>
    /// <returns>The normalized label; empty for null.</returns>
    public static string Key(string? value)
    {
        return Whitespace().Replace((value ?? string.Empty).Trim().ToLowerInvariant(), " ")
            .Replace('ё', 'е').Replace('’', '\'').Replace('‘', '\'').Replace('ʻ', '\'').Replace('ʼ', '\'');
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
