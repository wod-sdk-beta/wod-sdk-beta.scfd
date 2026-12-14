using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;

/// <summary>Represents the source rows a sync adds, updates, retires and restores, and the sources it leaves.</summary>
internal sealed record ContentSourceSyncPlan
{
    /// <summary>Gets the declared sources the store does not hold yet.</summary>
    public IReadOnlyList<ContentSourceEntity> Added { get; init; } = [];

    /// <summary>Gets the registered sources whose name or read method changed.</summary>
    public IReadOnlyList<ContentSourceEntity> Updated { get; init; } = [];

    /// <summary>Gets the registered sources no package declares any more.</summary>
    public IReadOnlyList<ContentSourceEntity> Retired { get; init; } = [];

    /// <summary>Gets the retired sources a package declares again, under their own id.</summary>
    public IReadOnlyList<ContentSourceEntity> Restored { get; init; } = [];

    /// <summary>Gets the declared sources the sync leaves as stored.</summary>
    public IReadOnlyList<ContentSourceSyncConflict> Conflicts { get; init; } = [];

    /// <summary>Gets whether the sync writes no source.</summary>
    public bool IsEmpty => Added.Count + Updated.Count + Retired.Count + Restored.Count == 0;
}
