using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Text;

/// <summary>Removes U+0000 from what a store is given: PostgreSQL accepts it in neither text nor jsonb.</summary>
public static partial class StoredText
{
    /// <summary>Removes the character from a text value.</summary>
    /// <param name="value">The text, or null.</param>
    /// <returns>The text without the character; null for null.</returns>
    [return: NotNullIfNotNull(nameof(value))]
    public static string? Clean(string? value)
    {
        return value?.Replace("\0", string.Empty, StringComparison.Ordinal);
    }

    /// <summary>Removes the character's escape from a JSON document.</summary>
    /// <param name="json">The JSON document.</param>
    /// <returns>The document without the escape.</returns>
    public static string CleanJson(string json)
    {
        return EscapedNul().Replace(json, "$1");
    }

    /// <summary>Returns an element's JSON without the character's escape, or null without an element.</summary>
    /// <param name="element">The element, or null.</param>
    /// <returns>The element's JSON, or null.</returns>
    public static string? CleanJson(JsonElement? element)
    {
        return element is { } value ? CleanJson(value.GetRawText()) : null;
    }

    // An odd number of backslashes before u0000 makes the escape; an even number spells the text \u0000.
    [GeneratedRegex(@"(?<!\\)((?:\\\\)*)\\u0000")]
    private static partial Regex EscapedNul();
}
