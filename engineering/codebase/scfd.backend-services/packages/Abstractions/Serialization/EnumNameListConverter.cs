using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Serialization;

/// <summary>Reads and writes a list of enum values by their camelCase member names, one name per element.</summary>
/// <remarks>A name is read in any case, with surrounding spaces ignored. A number, an unknown name or several names in one
/// element is refused: the shared string enum converter combines a comma-separated element into another member. A value
/// outside the enum is written as its number, which the reader refuses, so a client gets the server's answer.</remarks>
/// <typeparam name="TEnum">The enum each element carries.</typeparam>
internal sealed class EnumNameListConverter<TEnum> : JsonConverter<IReadOnlyList<TEnum>>
    where TEnum : struct, Enum
{
    private static readonly TEnum[] Values = Enum.GetValues<TEnum>();
    private static readonly string[] Names = [.. Values.Select(Name)];

    /// <inheritdoc />
    public override IReadOnlyList<TEnum> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
            throw new JsonException($"A list of {string.Join(", ", Names)} is required.");

        var values = new List<TEnum>();

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            string? name = reader.TokenType == JsonTokenType.String ? reader.GetString()!.Trim() : null;
            int index = Array.FindIndex(Names, known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
                throw new JsonException($"'{name}' is not one of {string.Join(", ", Names)}.");

            values.Add(Values[index]);
        }

        return values;
    }

    /// <inheritdoc />
    public override void Write(Utf8JsonWriter writer, IReadOnlyList<TEnum> value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();

        foreach (var item in value)
            writer.WriteStringValue(Name(item));

        writer.WriteEndArray();
    }

    private static string Name(TEnum value) => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());
}
