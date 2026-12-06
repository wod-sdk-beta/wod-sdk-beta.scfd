namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.ReadProjections;

/// <summary>Represents one <c>scfd.subscription_event</c> row a pull reads, its payload and its match still as stored text.</summary>
/// <param name="TransactionId">The writing transaction's id, the first half of the cursor.</param>
/// <param name="Id">The row id, the second half of the cursor.</param>
/// <param name="EventId">The event's identifier.</param>
/// <param name="ItemId">The item the event is about.</param>
/// <param name="Type">The stored event type.</param>
/// <param name="OccurredAt">When the event occurred.</param>
/// <param name="PostId">The post, or null for an event of none.</param>
/// <param name="Revision">The post's revision, or null.</param>
/// <param name="LinkId">The link, or null.</param>
/// <param name="RunId">The run, or null.</param>
/// <param name="Reason">The reason, or null.</param>
/// <param name="Payload">The stored payload as JSON text, or null.</param>
/// <param name="Matched">The stored match as JSON text, or null.</param>
internal sealed record SubscriptionEventReadProjection(ulong TransactionId, long Id, Guid EventId, string ItemId, string Type, DateTimeOffset OccurredAt,
    Guid? PostId, int? Revision, Guid? LinkId, Guid? RunId, string? Reason, string? Payload, string? Matched);
