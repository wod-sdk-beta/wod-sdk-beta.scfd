using System.Collections.Frozen;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;

/// <summary>Represents the publisher range a sync writes: every declared publisher, and which ones were retired.</summary>
internal sealed record ContentPublisherSyncPlan
{
    /// <summary>Gets one proposed row per declared publisher, in declaration order; the ids are proposals only.</summary>
    public IReadOnlyList<ContentPublisherEntity> Inputs { get; init; } = [];

    /// <summary>Gets the declared keys whose stored row had <c>IsRegistered</c> false when the plan read it.</summary>
    public IReadOnlySet<OrganizationKey> UnregisteredKeys { get; init; } = FrozenSet<OrganizationKey>.Empty;
}
