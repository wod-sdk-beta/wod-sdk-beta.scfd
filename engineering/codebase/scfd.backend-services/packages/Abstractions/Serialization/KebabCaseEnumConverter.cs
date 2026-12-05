using System.Text.Json;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Serialization;

/// <summary>Reads and writes an enum field by its member names in kebab-case, rejecting unknown names, integer values and comma-separated names.</summary>
/// <typeparam name="TEnum">The enum the field carries.</typeparam>
internal sealed class KebabCaseEnumConverter<TEnum>() : StrictEnumConverter(JsonNamingPolicy.KebabCaseLower)
    where TEnum : struct, Enum
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert) => typeToConvert == typeof(TEnum);
}
