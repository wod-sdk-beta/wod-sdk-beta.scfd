using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;

/// <summary>Represents the publisher rows a sync adds, updates, retires and restores, as written.</summary>
internal sealed record ContentPublisherSyncPlan
{
    /// <summary>Gets the declared publishers the store does not hold yet.</summary>
    public IReadOnlyList<ContentPublisherEntity> Added { get; init; } = [];

    /// <summary>Gets the registered publishers whose name, description or logo changed.</summary>
    public IReadOnlyList<ContentPublisherEntity> Updated { get; init; } = [];

    /// <summary>Gets the registered publishers no package declares any more.</summary>
    public IReadOnlyList<ContentPublisherEntity> Retired { get; init; } = [];

    /// <summary>Gets the retired publishers a package declares again, under their own id.</summary>
    public IReadOnlyList<ContentPublisherEntity> Restored { get; init; } = [];

    /// <summary>Gets whether the sync writes no publisher.</summary>
    public bool IsEmpty => Added.Count + Updated.Count + Retired.Count + Restored.Count == 0;
}
