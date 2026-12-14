using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;

/// <summary>Represents what one content package sync wrote, as counts, and the sources it left as stored.</summary>
public sealed record ContentPackageSyncSummary
{
    /// <summary>Gets the number of publishers added.</summary>
    public int ContentPublishersAdded { get; init; }

    /// <summary>Gets the number of publishers updated.</summary>
    public int ContentPublishersUpdated { get; init; }

    /// <summary>Gets the number of publishers retired.</summary>
    public int ContentPublishersRetired { get; init; }

    /// <summary>Gets the number of publishers restored.</summary>
    public int ContentPublishersRestored { get; init; }

    /// <summary>Gets the number of sources added.</summary>
    public int ContentSourcesAdded { get; init; }

    /// <summary>Gets the number of sources updated.</summary>
    public int ContentSourcesUpdated { get; init; }

    /// <summary>Gets the number of sources retired.</summary>
    public int ContentSourcesRetired { get; init; }

    /// <summary>Gets the number of sources restored.</summary>
    public int ContentSourcesRestored { get; init; }

    /// <summary>Gets the number of category rows added.</summary>
    public int CategoriesAdded { get; init; }

    /// <summary>Gets the number of category rows whose route was updated.</summary>
    public int CategoriesUpdated { get; init; }

    /// <summary>Gets the ids of the sources added.</summary>
    public IReadOnlyList<Guid> AddedContentSourceIds { get; init; } = [];

    /// <summary>Gets the declared sources the sync left as stored.</summary>
    public IReadOnlyList<ContentSourceSyncConflict> Conflicts { get; init; } = [];
}
