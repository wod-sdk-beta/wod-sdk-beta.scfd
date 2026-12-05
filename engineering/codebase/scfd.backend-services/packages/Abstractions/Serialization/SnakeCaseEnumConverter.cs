using System.Text.Json;
using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Serialization;

/// <summary>Reads and writes an enum field by its member names in snake_case, rejecting unknown names and integer values.</summary>
/// <typeparam name="TEnum">The enum the field carries.</typeparam>
internal sealed class SnakeCaseEnumConverter<TEnum>() : JsonStringEnumConverter<TEnum>(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false)
    where TEnum : struct, Enum;
