using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Maps an enum to the wire strings its JSON converter writes, which the store holds, and back.</summary>
internal static class EnumWireMap<TEnum> where TEnum : struct, Enum
{
    private static readonly Dictionary<TEnum, string> Texts =
        Enum.GetValues<TEnum>().ToDictionary(value => value, value => JsonSerializer.SerializeToElement(value).GetString()!);

    private static readonly Dictionary<string, TEnum> Values = Texts.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    /// <summary>Returns the wire string of a value.</summary>
    internal static string ToText(TEnum value) => Texts[value];

    /// <summary>Returns the value of a wire string; any other text raises.</summary>
    internal static TEnum Parse(string text) => Values[text];
}
