using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Foundation.Localization;

/// <summary>Represents a JSON document with texts for a reader inside, such as the titles of a schema.</summary>
/// <remarks>Described in <c>localized-texts.md</c>.</remarks>
/// <param name="build">Builds the document for a reader's culture; null is the default language.</param>
[JsonConverter(typeof(LocalizedJsonConverter))]
public sealed class LocalizedJson(Func<CultureInfo?, JsonElement> build)
{
    /// <summary>Converts a document that reads the same in every language.</summary>
    /// <param name="json">The document.</param>
    public static implicit operator LocalizedJson(JsonElement json) => new(_ => json);

    /// <summary>Returns the document of a reader.</summary>
    /// <param name="culture">The reader's culture, or null for the default language.</param>
    public JsonElement In(CultureInfo? culture) => build(culture);
}
