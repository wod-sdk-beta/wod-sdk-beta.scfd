using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Maps a <see cref="DeliveryEventType"/> to the dotted text the log stores, and back.</summary>
internal static class DeliveryEventTypeExtensions
{
    private static readonly Dictionary<DeliveryEventType, string> Texts =
        Enum.GetValues<DeliveryEventType>().ToDictionary(value => value, value => JsonSerializer.SerializeToElement(value).GetString()!);

    private static readonly Dictionary<string, DeliveryEventType> Values = Texts.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

    /// <summary>Returns the stored text of a type: its wire string, which the item hash also takes.</summary>
    internal static string ToText(this DeliveryEventType type) => Texts[type];

    /// <summary>Returns the type of a stored text; the column's CHECK allows no other.</summary>
    internal static DeliveryEventType Parse(string text) => Values[text];
}
