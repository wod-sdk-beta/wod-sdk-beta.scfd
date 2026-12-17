using System.Collections.Frozen;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;

/// <summary>Represents the source range a sync writes: every declared source, and which ones were retired.</summary>
internal sealed record ContentSourceSyncPlan
{
    /// <summary>Gets one proposed row per declared source, in declaration order, under its stored publisher id.</summary>
    public IReadOnlyList<ContentSourceEntity> Inputs { get; init; } = [];

    /// <summary>Gets the declared keys whose stored row had <c>IsRegistered</c> false when the plan read it.</summary>
    public IReadOnlySet<ContentSourceKey> UnregisteredKeys { get; init; } = FrozenSet<ContentSourceKey>.Empty;
}
