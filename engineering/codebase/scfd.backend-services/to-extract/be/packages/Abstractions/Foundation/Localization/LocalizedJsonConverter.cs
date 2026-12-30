using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Foundation.Localization;

/// <summary>Writes the document of one reader, and reads a document as one without translations.</summary>
/// <param name="culture">Returns the reader's culture at each write.</param>
public sealed class LocalizedJsonConverter(Func<CultureInfo?> culture) : JsonConverter<LocalizedJson>
{
    /// <summary>Creates a converter that writes the document of the default language.</summary>
    public LocalizedJsonConverter()
        : this(static () => null)
    {
    }

    /// <inheritdoc />
    public override LocalizedJson Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options) => JsonElement.ParseValue(ref reader);

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        LocalizedJson value,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        value.In(culture()).WriteTo(writer);
    }
}
