namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.Models;

/// <summary>Represents one stored subscription event a pull reads, its payload and its match still as stored text.</summary>
internal sealed record SubscriptionEventModel
{
    /// <summary>Gets the writing transaction's id, the first half of the cursor.</summary>
    public required ulong TransactionId { get; init; }

    /// <summary>Gets the row id, the second half of the cursor.</summary>
    public required long Id { get; init; }

    /// <summary>Gets the event's identifier.</summary>
    public required Guid EventId { get; init; }

    /// <summary>Gets the item the event is about.</summary>
    public required string ItemId { get; init; }

    /// <summary>Gets the stored event type.</summary>
    public required string Type { get; init; }

    /// <summary>Gets when the event occurred.</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>Gets the post, or null for an event of none.</summary>
    public Guid? PostId { get; init; }

    /// <summary>Gets the post's revision, or null.</summary>
    public int? Revision { get; init; }

    /// <summary>Gets the link, or null.</summary>
    public Guid? LinkId { get; init; }

    /// <summary>Gets the run, or null.</summary>
    public Guid? RunId { get; init; }

    /// <summary>Gets the reason, or null.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets the stored payload as JSON text, or null.</summary>
    public string? Payload { get; init; }

    /// <summary>Gets the stored match as JSON text, or null.</summary>
    public string? Matched { get; init; }
}
