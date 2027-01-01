using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;

namespace WoD.Sdk.Beta.Be.Scfd.Serialization;

/// <summary>Reads and writes an enum field by its member names as declared, strictly.</summary>
/// <typeparam name="TEnum">The enum the field carries.</typeparam>
internal sealed class PascalCaseEnumConverter<TEnum>() : StrictEnumConverter(namingPolicy: null)
    where TEnum : struct, Enum
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert == typeof(TEnum);
    }
}
