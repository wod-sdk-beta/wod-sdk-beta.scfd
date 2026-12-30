using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents the content sources and publishers available as search filters.</summary>
/// <param name="ContentSources">Eligible sources, including sources with no collected posts.</param>
/// <param name="ContentPublishers">Publishers represented by those sources.</param>
public sealed record PostSearchSources(IReadOnlyList<PostSearchSource> ContentSources, IReadOnlyList<PostSearchPublisher> ContentPublishers);

/// <summary>Represents a content source available as a search filter.</summary>
/// <param name="Id">The UUID used in the source filters.</param>
/// <param name="ContentPublisherId">The source's publisher UUID.</param>
/// <param name="Name">The source's name.</param>
/// <param name="Key">The source's unique key.</param>
/// <param name="PlatformInstanceType">The platform the source publishes on, such as Instagram.</param>
/// <param name="Status">The source's current availability.</param>
/// <param name="ModelProcessingModeType">The source's model processing policy.</param>
public sealed record PostSearchSource(
    Guid Id,
    Guid ContentPublisherId,
    string Name,
    string Key,
    PlatformInstanceType PlatformInstanceType,
    ContentSourceStatus Status,
    ModelProcessingModeType ModelProcessingModeType);

/// <summary>Represents a content publisher available as a search filter.</summary>
/// <param name="Id">The UUID used in the publisher filters.</param>
/// <param name="Name">The publisher's display name.</param>
public sealed record PostSearchPublisher(Guid Id, string Name);
