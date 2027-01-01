using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Maps a <see cref="DeliveryEventType"/> to the dotted text the log stores, and back.</summary>
internal static class DeliveryEventTypeExtensions
{
    /// <summary>Returns the stored text of a type: its wire string, which the item hash also takes.</summary>
    internal static string ToText(this DeliveryEventType type)
    {
        return EnumWireMap<DeliveryEventType>.ToText(type);
    }

    /// <summary>Returns the type of a stored text; the column's CHECK allows no other.</summary>
    internal static DeliveryEventType Parse(string text)
    {
        return EnumWireMap<DeliveryEventType>.Parse(text);
    }
}
