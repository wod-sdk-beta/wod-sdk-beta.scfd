using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Represents an event of a stored post that a subscribe, a selector change or an adoption writes.</summary>
/// <param name="Post">The post revision the event carries.</param>
/// <param name="Type">The event's type.</param>
/// <param name="Reason">Why it is written: <c>backfill</c> or <c>resync</c>.</param>
/// <param name="Matched">The verdict json of a selector subscription, or null.</param>
/// <param name="ItemSuffix">The end of the item id's source text, or null.</param>
internal readonly record struct DeliveryBackfillEvent(
    PostModel Post,
    DeliveryEventType Type,
    string Reason,
    string? Matched,
    string? ItemSuffix);
