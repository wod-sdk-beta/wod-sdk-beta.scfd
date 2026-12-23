using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents the result of provisioning Ocharo sources and subscriptions.</summary>
/// <param name="TenantId">The Ocharo tenant.</param>
/// <param name="ContentSources">The pipelines and filtered pull routes.</param>
public sealed record OcharoSetup(Guid TenantId, IReadOnlyList<OcharoContentSourceRegistration> ContentSources)
{
    /// <summary>Gets the tenant's selector subscription ID, when included in setup.</summary>
    public Guid? SelectorSubscriptionId { get; init; }

    /// <summary>Gets the selector subscription's status, when included in setup.</summary>
    public SubscriptionStatus? SelectorStatus { get; init; }

    /// <summary>Gets the selector subscription's current version, when included in setup.</summary>
    public int? SelectorVersion { get; init; }

    /// <summary>Gets the keys of the catalog entries skipped by setup.</summary>
    /// <remarks>Keys use the form <c>ocharo.{contentPublisherId}</c>.</remarks>
    public IReadOnlyList<string> Skipped { get; init; } = [];
}
