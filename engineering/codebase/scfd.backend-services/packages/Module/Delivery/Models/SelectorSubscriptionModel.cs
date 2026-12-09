using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.Models;

/// <summary>Represents the stored fields a selector subscription's operations read.</summary>
internal sealed record SelectorSubscriptionModel
{
    /// <summary>Gets the subscription's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the owning tenant.</summary>
    public required Guid TenantId { get; init; }

    /// <summary>Gets the stored subscription type.</summary>
    public required string Type { get; init; }

    /// <summary>Gets the stored subscription status.</summary>
    public required string Status { get; init; }

    /// <summary>Gets the selector subscription's name, or null for a channel.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the stored selector, or null for a channel.</summary>
    public SubscriptionSelector? Selector { get; init; }

    /// <summary>Gets the stored selector's version, or null for a channel.</summary>
    public int? Version { get; init; }

    /// <summary>Gets the consumer schema the subscription asked for, or null.</summary>
    public string? Schema { get; init; }

    /// <summary>Gets the subscription's routing context.</summary>
    public required IReadOnlyDictionary<string, string> Context { get; init; }
}
