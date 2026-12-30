using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a post as it appeared at a source.</summary>
public sealed record ContentSourcePostModel
{
    /// <summary>Gets the post's identifier.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the resolved title, else the source link's URL.</summary>
    public required string Title { get; init; }

    /// <summary>Gets what the post is; <see cref="PostType.Other"/> when extraction named no kind.</summary>
    public required PostType Type { get; init; }

    /// <summary>Gets the post's rolled-up existence state.</summary>
    public required PostStatus Status { get; init; }

    /// <summary>Gets the post's revision.</summary>
    public required int Revision { get; init; }

    /// <summary>Gets when the post was first captured (UTC).</summary>
    public required DateTimeOffset FirstSeenAt { get; init; }

    /// <summary>Gets the post's last material change (UTC).</summary>
    public required DateTimeOffset LastUpdatedAt { get; init; }

    /// <summary>Gets when the post went gone at the source; null while it is live.</summary>
    public DateTimeOffset? GoneAt { get; init; }

    /// <summary>Gets the section whose run first captured the post from this source; null when no run did.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets the language of the post's text, or the locale of its page when the text tells none.</summary>
    public string? Language { get; init; }

    /// <summary>Gets the event's start as stated in the post.</summary>
    public string? StartsAt { get; init; }

    /// <summary>Gets the event's end when the post states it.</summary>
    public string? EndsAt { get; init; }

    /// <summary>Gets when the post was published at the source, when known.</summary>
    public string? PostedAt { get; init; }

    /// <summary>Gets the URL of the source's first link to the post.</summary>
    public string? Url { get; init; }

    /// <summary>Gets the confirmed content match to another external URL, when one exists.</summary>
    public PostDuplicateModel? Duplicate { get; init; }

    /// <summary>Gets the first image address, using the private stored copy when available.</summary>
    public string? ImageUrl { get; init; }

    /// <summary>Gets the post's image addresses in gallery order.</summary>
    public IReadOnlyList<string> ImageUrls { get; init; } = [];

    /// <summary>Gets unresolved photo and phone capture issues on a post detail lookup.</summary>
    public IReadOnlyList<string> CaptureFlags { get; init; } = [];

    /// <summary>Gets the essential housing facts for a card, when a housing projection exists.</summary>
    public ContentSourceListingSummary? Listing { get; init; }

    /// <summary>Gets the publisher category's key, a value of the section facet; null without item-level evidence.</summary>
    public string? PublisherCategoryKey { get; init; }

    /// <summary>Gets the label of <see cref="PublisherCategoryKey"/>.</summary>
    public LocalizedText? PublisherCategory { get; init; }

    /// <summary>Gets the source adapter's timing at the query's reference time.</summary>
    public EventTimingType? EventTimingType { get; init; }

    /// <summary>Gets the venue explicitly named in the captured post, when available.</summary>
    public string? Venue { get; init; }

    /// <summary>Gets the city explicitly named in the captured post, when available.</summary>
    public string? City { get; init; }
}

/// <summary>Represents the housing facts of a source's listing.</summary>
/// <param name="PropertyType">The kind of property offered.</param>
/// <param name="Rooms">The stated number of rooms.</param>
/// <param name="TotalAreaM2">The total area in square metres.</param>
/// <param name="Floor">The signed unit level.</param>
/// <param name="BuildingFloors">The number of floors in the building.</param>
/// <param name="City">The published city.</param>
/// <param name="District">The published district.</param>
/// <param name="TransactionType">The transaction kind.</param>
/// <param name="PeriodType">The price period.</param>
/// <param name="Price">The published asking price.</param>
public sealed record ContentSourceListingSummary(
    ListingPropertyType? PropertyType,
    short? Rooms,
    decimal? TotalAreaM2,
    short? Floor,
    short? BuildingFloors,
    string? City,
    string? District,
    ListingTransactionType? TransactionType,
    ListingPeriodType? PeriodType,
    ListingMoney? Price);
