using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Foundation.Localization;

/// <summary>Writes a localized text as one plain string, and reads a plain string as its default text.</summary>
/// <param name="culture">Returns the reader's culture at each write.</param>
public sealed class LocalizedTextJsonConverter(Func<CultureInfo?> culture) : JsonConverter<LocalizedText>
{
    /// <summary>Creates a converter that writes the default text.</summary>
    public LocalizedTextJsonConverter()
        : this(static () => null)
    {
    }

    /// <inheritdoc />
    public override LocalizedText Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String ? new LocalizedText(reader.GetString()!) : throw new JsonException("A localized text is a JSON string.");

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        LocalizedText value,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        writer.WriteStringValue(value.In(culture()));
    }
}
