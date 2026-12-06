using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.ReadProjections;

/// <summary>Represents the stored fields a selector subscription's operations read.</summary>
/// <param name="Id">The subscription's identifier.</param>
/// <param name="TenantId">The owning tenant.</param>
/// <param name="Kind">The stored subscription kind.</param>
/// <param name="State">The stored subscription state.</param>
/// <param name="Name">The selector subscription's name, or null for a channel.</param>
/// <param name="Selector">The stored selector, or null for a channel.</param>
/// <param name="Version">The stored selector's version, or null for a channel.</param>
/// <param name="Schema">The consumer schema the subscription asked for, or null.</param>
/// <param name="Context">The subscription's routing context.</param>
internal sealed record SubscriptionReadProjection(Guid Id, Guid TenantId, string Kind, string State, string? Name, SubscriptionSelector? Selector,
    int? Version, string? Schema, IReadOnlyDictionary<string, string> Context);
