using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Serialization;

/// <summary>Reads and writes enums by their member names in one casing, rejecting unknown names, integer values and, for an
/// enum without <see cref="FlagsAttribute"/>, comma-separated names.</summary>
/// <remarks>The framework's string enum converter does the writing and the name matching; on its own it also reads
/// <c>"off,gaps"</c> as the members combined, which can be a third member. A generated JSON schema loses the value list of an
/// enum read through this converter, so options that build a schema keep the framework's and read through a
/// <see cref="ReadCopy"/> of themselves.</remarks>
/// <param name="namingPolicy">The casing of the names; null keeps them as declared.</param>
internal class StrictEnumConverter(JsonNamingPolicy? namingPolicy) : JsonConverterFactory
{
    private readonly JsonStringEnumConverter _names = new(namingPolicy, allowIntegerValues: false);

    /// <summary>Copies options for reading: the same shape and rules, with camelCase enum names read strictly.</summary>
    /// <param name="options">The options that write and build schemas; left as they are.</param>
    internal static JsonSerializerOptions ReadCopy(JsonSerializerOptions options)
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
