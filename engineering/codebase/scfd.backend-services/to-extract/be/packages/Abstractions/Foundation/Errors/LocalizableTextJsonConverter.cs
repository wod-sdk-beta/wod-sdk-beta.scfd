using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Foundation.Errors;

/// <summary>Writes a <see cref="LocalizableText"/> as one plain string and reads one back without a key.</summary>
/// <param name="say">Returns the string a reader gets, at each write.</param>
public sealed class LocalizableTextJsonConverter(Func<LocalizableText, string> say) : JsonConverter<LocalizableText>
{
    /// <summary>Creates a converter that writes the text as it was written.</summary>
    public LocalizableTextJsonConverter()
        : this(static sentence => sentence.Text)
    {
    }

    /// <inheritdoc />
    public override LocalizableText? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options) => reader.GetString();

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        LocalizableText value,
        JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(value);

        writer.WriteStringValue(say(value));
    }
}
