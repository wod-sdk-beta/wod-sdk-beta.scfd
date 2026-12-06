using System.Text.RegularExpressions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

/// <summary>Normalizes the labels a source states, such as an attribute name or a currency word.</summary>
public static partial class SourceLabels
{
    /// <summary>Normalizes a label for comparison: trimmed, lowercased, single-spaced, <c>ё</c> as <c>е</c> and every
    /// apostrophe as <c>'</c>.</summary>
    /// <param name="value">The label.</param>
    /// <returns>The normalized label; empty for null.</returns>
    public static string Key(string? value) => Whitespace().Replace((value ?? string.Empty).Trim().ToLowerInvariant(), " ")
        .Replace('ё', 'е').Replace('’', '\'').Replace('‘', '\'').Replace('ʻ', '\'').Replace('ʼ', '\'');

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
