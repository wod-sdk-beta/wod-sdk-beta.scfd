using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Removes U+0000 from what the store is given: PostgreSQL accepts it in neither text nor jsonb.</summary>
internal static partial class StoredText
{
    /// <summary>Removes the character from a text value.</summary>
    [return: NotNullIfNotNull(nameof(value))]
    internal static string? Clean(string? value) => value?.Replace("\0", string.Empty, StringComparison.Ordinal);

    /// <summary>Removes the character's escape from a JSON document.</summary>
    internal static string CleanJson(string json) => EscapedNul().Replace(json, "$1");

    /// <summary>Returns an element's JSON without the character's escape, or null without an element.</summary>
    internal static string? CleanJson(JsonElement? element) => element is { } value ? CleanJson(value.GetRawText()) : null;

    /// <summary>Removes the character from every text a capture's row stores.</summary>
    internal static Capture Clean(Capture capture) => capture with
    {
        ExternalKey = Clean(capture.ExternalKey), Url = Clean(capture.Url), RequestUrl = Clean(capture.RequestUrl), FinalUrl = Clean(capture.FinalUrl),
        OriginKey = Clean(capture.OriginKey), Locale = Clean(capture.Locale), ContentType = Clean(capture.ContentType),
        Warnings = [.. capture.Warnings.Select(warning => Clean(warning))],
    };

    /// <summary>Removes the character from every text of an envelope, nested fields included.</summary>
    internal static PostEnvelope Clean(PostEnvelope envelope)
    {
        string json = StoreJson.Write(envelope);
        string clean = CleanJson(json);

        return clean.Length == json.Length ? envelope : StoreJson.Read(clean, envelope);
    }

    // An odd number of backslashes before u0000 makes the escape; an even number spells the text \u0000.
    [GeneratedRegex(@"(?<!\\)((?:\\\\)*)\\u0000")]
    private static partial Regex EscapedNul();
}
