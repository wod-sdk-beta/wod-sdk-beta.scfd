using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Holds the value converters the context's mappings share.</summary>
internal static class ScfdValueConverters
{
    /// <summary>Converts an enum to the schema's snake_case text; native enum columns need none.</summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <returns>A converter that writes a member as its snake_case name and reads it back.</returns>
    public static ValueConverter<TEnum, string> Text<TEnum>() where TEnum : struct, Enum
    {
        return new(value => SnakeCaseEnum<TEnum>.ToText(value), text => SnakeCaseEnum<TEnum>.Parse(text));
    }
}
