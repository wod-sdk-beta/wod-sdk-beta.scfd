using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

/// <summary>Reads and writes a <see cref="ContentSourceKey"/> as a plain JSON string.</summary>
public sealed class ContentSourceKeyJsonConverter : JsonConverter<ContentSourceKey>
{
    /// <inheritdoc />
    public override ContentSourceKey Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException("Supply a content source key as a JSON string.");

        return new ContentSourceKey(reader.GetString()!);
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, ContentSourceKey value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Value);
    }
}
