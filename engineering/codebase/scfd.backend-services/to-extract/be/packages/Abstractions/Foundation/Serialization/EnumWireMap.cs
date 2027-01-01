using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Foundation.Serialization;

/// <summary>Maps an enum to the wire strings its JSON converter writes, and back.</summary>
/// <typeparam name="TEnum">The enum type.</typeparam>
public static class EnumWireMap<TEnum> where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, string> Texts =
        Enum.GetValues<TEnum>().Distinct().ToDictionary(value => value, value => JsonSerializer.SerializeToElement(value).GetString()!);

    private static readonly Dictionary<string, TEnum> Values = Texts.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    /// <summary>Returns the wire string of a value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The string the converter writes.</returns>
    public static string ToText(TEnum value)
    {
        return Texts[value];
    }

    /// <summary>Returns the value of a wire string; any other text raises.</summary>
    /// <param name="text">The wire string.</param>
    /// <returns>The value.</returns>
    public static TEnum Parse(string text)
    {
        return Values[text];
    }
}
