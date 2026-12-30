using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Foundation.Identifiers;

/// <summary>Reads and writes a typed string key as a plain JSON string.</summary>
/// <remarks>Builds the key unchecked; <see cref="StringKeys.IsValid{TKey}(string?)"/> judges it.</remarks>
/// <typeparam name="TKey">The key type.</typeparam>
public sealed class StringKeyJsonConverter<TKey> : JsonConverter<TKey> where TKey : IStringKey<TKey>
{
    /// <inheritdoc />
    /// <exception cref="JsonException">The token is not a JSON string.</exception>
    public override TKey Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException($"Supply a {typeof(TKey).Name} as a JSON string.");

        return TKey.Create(reader.GetString()!);
    }

    /// <inheritdoc />
    public override void Write(
        Utf8JsonWriter writer,
        TKey value,
        JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.Value);
    }
}
