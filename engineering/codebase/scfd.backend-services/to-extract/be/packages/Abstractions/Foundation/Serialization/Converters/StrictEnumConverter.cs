using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;

/// <summary>Reads and writes enums by name in one casing, refusing unknown names, numbers and lists of names.</summary>
/// <remarks>Options that build a schema keep the framework's converter and read via <see cref="ReadCopy"/>.</remarks>
/// <param name="namingPolicy">The casing of the names; null keeps them as declared.</param>
public class StrictEnumConverter(JsonNamingPolicy? namingPolicy) : JsonConverterFactory
{
    private readonly JsonStringEnumConverter _names = new(namingPolicy, allowIntegerValues: false);

    /// <summary>Copies options for reading, with camelCase enum names read strictly.</summary>
    /// <param name="options">The options that write and build schemas; left as they are.</param>
    /// <returns>The copy to read with.</returns>
    public static JsonSerializerOptions ReadCopy(JsonSerializerOptions options)
    {
        var read = new JsonSerializerOptions(options);
        // The first converter that takes a type wins, so this one goes ahead of the framework's.
        read.Converters.Insert(0, new StrictEnumConverter(JsonNamingPolicy.CamelCase));

        return read;
    }

    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    /// <inheritdoc />
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var names = _names.CreateConverter(typeToConvert, options);

        return typeToConvert.IsDefined(typeof(FlagsAttribute), inherit: false)
            ? names
            : (JsonConverter)Activator.CreateInstance(typeof(OneName<>).MakeGenericType(typeToConvert), names)!;
    }

    private sealed class OneName<TEnum>(JsonConverter<TEnum> names) : JsonConverter<TEnum>
        where TEnum : struct, Enum
    {
        public override TEnum Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            RejectSeveral(ref reader);

            return names.Read(ref reader, typeToConvert, options);
        }

        public override TEnum ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            RejectSeveral(ref reader);

            return names.ReadAsPropertyName(ref reader, typeToConvert, options);
        }

        public override void Write(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
            names.Write(writer, value, options);

        public override void WriteAsPropertyName(Utf8JsonWriter writer, TEnum value, JsonSerializerOptions options) =>
            names.WriteAsPropertyName(writer, value, options);

        private static void RejectSeveral(ref Utf8JsonReader reader)
        {
            if (reader.TokenType is JsonTokenType.String or JsonTokenType.PropertyName && reader.GetString()!.Contains(','))
                throw new JsonException();
        }
    }
}
