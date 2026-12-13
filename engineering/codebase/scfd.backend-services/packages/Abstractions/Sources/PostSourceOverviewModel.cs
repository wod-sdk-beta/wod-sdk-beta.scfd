using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a source's collection status, activity and host health.</summary>
public sealed record PostSourceOverviewModel
{
    /// <summary>Gets the source's identifier.</summary>
    public required Guid PostSourceId { get; init; }

    /// <summary>Gets the source's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the source's unique snake_case key.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the source's type: the platform it publishes on.</summary>
    public required PostSourceType Type { get; init; }

    /// <summary>Gets the source's canonical address.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the way the source is read.</summary>
    public required ContentSourceReadMethod ReadMethod { get; init; }

    /// <summary>Gets the catalog entry the source was set up for; null for a source registered by hand.</summary>
    public string? CatalogKey { get; init; }

    /// <summary>Gets the source's stored favicon address, when available.</summary>
    public string? FaviconUrl { get; init; }

    /// <summary>Gets the source's publisher; null when it has none.</summary>
    public Guid? PostPublisherId { get; init; }

    /// <summary>Gets where the source's collecting stands.</summary>
    public required PostSourceCollectionStatus Status { get; init; }

    /// <summary>Gets the source's master availability, independent of its sections' individual pauses.</summary>
    public PostSourceStatus PostSourceStatus { get; init; } = PostSourceStatus.Active;

    /// <summary>Gets the source's fetching permission; enabling the source never changes this permission.</summary>
    public PostSourcePermission Permission { get; init; } = PostSourcePermission.Open;

    /// <summary>Gets the newest post-details run across the source's sections, whatever its outcome.</summary>
    public PostSourcePostFollowUpCaptureModel? LastPostFollowUpCapture { get; init; }

    /// <summary>Gets the newest of those runs that succeeded, even with no new post; null before one.</summary>
    public PostSourcePostFollowUpCaptureModel? LastSuccessfulPostFollowUpCapture { get; init; }

    /// <summary>Gets the earliest next automatic run among the source's sections (UTC).</summary>
    public DateTimeOffset? NextPostFollowUpCaptureAt { get; init; }

    /// <summary>Gets how many distinct posts this source shows, including posts with no section.</summary>
    public int? PostCount { get; init; }

    /// <summary>Gets how many of the source's non-merged posts carry a tags answer, whatever its status.</summary>
    public int? ProcessedCount { get; init; }

    /// <summary>Gets daily counts of newly seen post links.</summary>
    /// <remarks>Counts are in chronological order by UTC day and end with today.</remarks>
    public required IReadOnlyList<int> NewPostsDaily { get; init; }

    /// <summary>Gets the source's sections, oldest first.</summary>
    public required IReadOnlyList<PostSourceSectionModel> Sections { get; init; }

    /// <summary>Gets the source's host health.</summary>
    public required PostSourceHealthModel Health { get; init; }
}
