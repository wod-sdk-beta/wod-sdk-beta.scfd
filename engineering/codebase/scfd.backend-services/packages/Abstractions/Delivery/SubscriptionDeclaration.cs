namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents a tenant's pull subscription declaration.</summary>
public sealed record SubscriptionDeclaration
{
    /// <summary>Gets the subscribing tenant.</summary>
    public required Guid TenantId { get; init; }
    /// <summary>Gets the pipeline for a channel subscription.</summary>
    public Guid? PipelineId { get; init; }
    /// <summary>Gets the selector subscription's name.</summary>
    public string? Name { get; init; }
    /// <summary>Gets the selector for a selector subscription.</summary>
    public SubscriptionSelector? Selector { get; init; }
    /// <summary>Gets the opaque routing context echoed on delivery.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();
    /// <summary>Gets the optional filter for a channel subscription.</summary>
    public string? FilterKey { get; init; }
    /// <summary>Gets the schema requested by the consumer.</summary>
    public string? Schema { get; init; }
    /// <summary>Gets which existing posts enter the new log.</summary>
    public BackfillModeType BackfillModeType { get; init; } = BackfillModeType.Live;
    /// <summary>Gets the start of the backfill window.</summary>
    public DateTimeOffset? BackfillSinceUtc { get; init; }
}
