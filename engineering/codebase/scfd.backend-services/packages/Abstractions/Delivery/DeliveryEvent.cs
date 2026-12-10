using System.Text.Json;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents an event in a subscription's delivery log.</summary>
/// <remarks>Delivery is at least once: apply the highest <c>Revision</c> per post, dedupe on <c>EventId</c>.</remarks>
public sealed record DeliveryEvent
{
    /// <summary>Gets the event's stable identifier, the dedupe key within one subscription.</summary>
    public required Guid EventId { get; init; }

    /// <summary>Gets the content identity, equal across subscriptions: a hash of post, revision and type.</summary>
    public required string ItemId { get; init; }

    /// <summary>Gets the subscription whose log holds the event.</summary>
    public required Guid SubscriptionId { get; init; }

    /// <summary>Gets the event's type, one of <see cref="DeliveryEventType"/>.</summary>
    [JsonConverter(typeof(PascalCaseEnumConverter<DeliveryEventType>))]
    public required DeliveryEventType Type { get; init; }

    /// <summary>Gets when the change happened (UTC).</summary>
    public required DateTimeOffset OccurredAtUtc { get; init; }

    /// <summary>Gets the pipeline the subscription follows; null for tag, keyword and selector subscriptions.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets the post the event is about.</summary>
    public Guid? PostId { get; init; }

    /// <summary>Gets the post's revision, monotonic per post.</summary>
    public int? Revision { get; init; }

    /// <summary>Gets the link the event is about.</summary>
    public Guid? LinkId { get; init; }

    /// <summary>Gets the run the event is about.</summary>
    public Guid? RunId { get; init; }

    /// <summary>Gets why the event was written: <c>ingest</c>, <c>backfill</c> or <c>resync</c>.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the subscription's context, echoed.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the selector's verdict on the revision; null for a channel subscription.</summary>
    public SubscriptionMatch? Match { get; init; }

    /// <summary>Gets the payload rendered from the post revision: base fields, links, media and capture refs.</summary>
    public JsonElement? Data { get; init; }
}
