using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Naming;

namespace WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;

/// <summary>Reads and writes an enum field by the snake_case names the store writes, strictly.</summary>
/// <typeparam name="TEnum">The enum the field carries.</typeparam>
public sealed class SnakeCaseEnumConverter<TEnum>() : StrictEnumConverter(new StoredNames())
    where TEnum : struct, Enum
{
    /// <inheritdoc />
    public override bool CanConvert(Type typeToConvert)
    {
        return typeToConvert == typeof(TEnum);
    }

    // The framework's snake_case policy keeps a digit on its word, so V2 would read v2 here and v_2 in the store.
    private sealed class StoredNames : JsonNamingPolicy
    {
        /// <inheritdoc />
        public override string ConvertName(string name)
        {
            return SnakeCaseNames.Of(name);
        }
    }
}
