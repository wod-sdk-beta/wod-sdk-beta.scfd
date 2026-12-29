namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents a tenant's interest (channel, tags, keywords or selector) with its own event log.</summary>
public sealed record SubscriptionModel
{
    /// <summary>Gets the subscription's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the tenant that subscribed.</summary>
    public required Guid TenantId { get; init; }

    /// <summary>Gets what the subscription follows.</summary>
    public required SubscriptionType Type { get; init; }

    /// <summary>Gets the pipeline a channel subscription follows; null for the other kinds.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets the selector subscription's name; null for the other kinds.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the selector a selector subscription follows; null for the other kinds.</summary>
    public SubscriptionSelector? Selector { get; init; }

    /// <summary>Gets the selector's version, from 1, raised by each change; null for the other kinds.</summary>
    public int? SelectorVersion { get; init; }

    /// <summary>Gets the tag keys or keyword sets a pool subscription matches.</summary>
    public IReadOnlyList<string> Rules { get; init; } = [];

    /// <summary>Gets how the log reaches the tenant.</summary>
    public required DeliveryModeType ModeType { get; init; }

    /// <summary>Gets the tenant's opaque routing data, echoed on every event.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();

    /// <summary>Gets the host-registered post filter, or null when the subscription accepts all posts.</summary>
    public string? FilterKey { get; init; }

    /// <summary>Gets the consumer schema extraction maps to, such as <c>wod.event.v1</c>.</summary>
    public string? Schema { get; init; }

    /// <summary>Gets how long posts may go unchecked; the pipeline's interval follows the smallest.</summary>
    public TimeSpan? MaxStaleness { get; init; }

    /// <summary>Gets what the log started with.</summary>
    public BackfillModeType BackfillModeType { get; init; } = BackfillModeType.Live;

    /// <summary>Gets the webhook endpoint for push delivery.</summary>
    public Uri? WebhookUrl { get; init; }

    /// <summary>Gets whether the subscription accumulates events.</summary>
    public required SubscriptionStatus Status { get; init; }

    /// <summary>Gets when the tenant subscribed (UTC).</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }

    /// <summary>Gets when the tenant last pulled the log (UTC, to the minute), or null when it never did.</summary>
    public DateTimeOffset? LastReadAtUtc { get; init; }

    /// <summary>Gets how many events wait for the next pull, or null in the answer of a write.</summary>
    /// <remarks>Counts to <see cref="DeliveryConstants.MaxPendingCount"/>; an event a pull returned no longer waits.</remarks>
    public int? Pending { get; init; }

    /// <summary>Gets whether more events wait than <see cref="Pending"/> counts.</summary>
    public bool HasMorePending { get; init; }

    /// <summary>Gets when the first waiting event occurred (UTC), or null when none waits.</summary>
    public DateTimeOffset? OldestPendingAtUtc { get; init; }
}
