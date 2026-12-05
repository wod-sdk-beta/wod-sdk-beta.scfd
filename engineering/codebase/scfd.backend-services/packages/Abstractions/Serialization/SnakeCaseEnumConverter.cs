using System.Text.Json;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Serialization;

/// <summary>Reads and writes an enum field by its member names in snake_case, rejecting unknown names, integer values and comma-separated names.</summary>
/// <typeparam name="TEnum">The enum the field carries.</typeparam>
internal sealed class SnakeCaseEnumConverter<TEnum>() : StrictEnumConverter(JsonNamingPolicy.SnakeCaseLower)
    where TEnum : struct, Enum
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert) => typeToConvert == typeof(TEnum);
}
