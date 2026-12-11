using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

/// <summary>Identifies a content source: its key, in lowercase snake_case.</summary>
/// <param name="Value">The key's text, such as <c>olx_uz_website</c>.</param>
/// <remarks>Checks no data when created; a key read from the wire is valid only after <see cref="IsValid"/> passed its text. Reads and writes as a plain JSON string.</remarks>
[JsonConverter(typeof(ContentSourceKeyJsonConverter))]
public readonly partial record struct ContentSourceKey(string Value)
{
    /// <summary>Holds the longest allowed key length.</summary>
    public const int MaxLength = 64;

    /// <summary>Holds the pattern for a key: lowercase snake_case.</summary>
    public const string Pattern = KeyConstants.SnakeCasePattern;

    /// <summary>Checks whether a text is a well-formed content source key.</summary>
    /// <param name="value">The text to check.</param>
    /// <returns>Whether the text is not empty, is at most <see cref="MaxLength"/> characters and matches <see cref="Pattern"/>.</returns>
    public static bool IsValid(string? value)
    {
        return value is { Length: > 0 and <= MaxLength } && PatternRegex().IsMatch(value);
    }

    /// <summary>Gets the key as its text.</summary>
    /// <returns>The key's text.</returns>
    public override string ToString()
    {
        return Value;
    }

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant)]
    private static partial Regex PatternRegex();
}
