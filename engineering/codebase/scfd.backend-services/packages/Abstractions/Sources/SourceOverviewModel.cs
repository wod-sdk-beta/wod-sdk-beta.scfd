namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents one registered source as the console's Sources area shows it: its state, last and next Post FollowUp Capture,
/// new posts per day, sections and host health.</summary>
public sealed record SourceOverviewModel
{
    /// <summary>Gets the source's identifier.</summary>
    public required Guid SourceId { get; init; }

    /// <summary>Gets the display name, else the handle.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the kind of origin the source is.</summary>
    public required SourceFamily Family { get; init; }

    /// <summary>Gets the source's normalized identity.</summary>
    public required string Handle { get; init; }

    /// <summary>Gets the catalog entry the source was set up for; null for a source registered by hand.</summary>
    public string? CatalogKey { get; init; }

    /// <summary>Gets the source's stored favicon address, when available.</summary>
    public string? FaviconUrl { get; init; }

    /// <summary>Gets the source's publisher; null when it has none.</summary>
    public Guid? PostPublisherId { get; init; }

    /// <summary>Gets where the source's collecting stands.</summary>
    public required SourceCollectionState State { get; init; }

    /// <summary>Gets the source's master availability, independent of its sections' individual pauses.</summary>
    public SourceState SourceState { get; init; } = SourceState.Active;

    /// <summary>Gets the source's fetching permission; enabling the source never changes this permission.</summary>
    public SourcePermission Permission { get; init; } = SourcePermission.Open;

    /// <summary>Gets the newest run across the source's sections that captures post details, a capture or a Post FollowUp Capture
    /// (<see cref="SourceCollectionSelection.DetailsKinds"/>), whatever its outcome. Discovery and processing runs never
    /// count: pagination alone does not cover the posts, and processing works on posts already stored.</summary>
    public SourcePostFollowUpCaptureModel? LastPostFollowUpCapture { get; init; }

    /// <summary>Gets the newest of those runs that succeeded — completed or partial, as
    /// <see cref="SourceCollectionSelection.IsSuccessful"/> tells, even with no new post — so the console can show when the
    /// source's posts were last covered; null before the first one.</summary>
    public SourcePostFollowUpCaptureModel? LastSuccessfulPostFollowUpCapture { get; init; }

    /// <summary>Gets the earliest next automatic collection or processing run among the source's sections (UTC).</summary>
    public DateTimeOffset? NextPostFollowUpCaptureAt { get; init; }

    /// <summary>Gets the number of distinct posts this source shows, including posts without a Post FollowUp Capture section.</summary>
    public int? PostCount { get; init; }

    /// <summary>Gets the number of the source's non-merged posts that carry a tags answer, whatever its status; it equals
    /// the total of the unfiltered processed list.</summary>
    public int? ProcessedCount { get; init; }

    /// <summary>Gets the source's post links first seen on each of the last
    /// <see cref="SourceConstants.OverviewDays"/> UTC days, oldest first; the last entry is today.</summary>
    public required IReadOnlyList<int> NewPostsDaily { get; init; }

    /// <summary>Gets the source's sections, oldest first.</summary>
    public required IReadOnlyList<SourceSectionModel> Sections { get; init; }

    /// <summary>Gets the source's host health.</summary>
    public required SourceHealthModel Health { get; init; }
}
