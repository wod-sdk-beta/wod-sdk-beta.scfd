using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;

namespace WoD.Sdk.Beta.Be.Scfd.Serialization;

/// <summary>Reads and writes an enum field by its member names in kebab-case, strictly.</summary>
/// <typeparam name="TEnum">The enum the field carries.</typeparam>
internal sealed class KebabCaseEnumConverter<TEnum>() : StrictEnumConverter(JsonNamingPolicy.KebabCaseLower)
    where TEnum : struct, Enum
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert == typeof(TEnum);
    }
}
