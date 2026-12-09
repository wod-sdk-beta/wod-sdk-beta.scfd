using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents the post sources and publishers available as search filters.</summary>
/// <param name="PostSources">Eligible sources, including sources with no collected posts.</param>
/// <param name="PostPublishers">Publishers represented by those sources.</param>
public sealed record PostSearchSources(IReadOnlyList<PostSearchSource> PostSources, IReadOnlyList<PostSearchPublisher> PostPublishers);

/// <summary>Represents a post source available as a search filter.</summary>
/// <param name="Id">The UUID used in the source filters.</param>
/// <param name="PostPublisherId">The source's publisher UUID.</param>
/// <param name="Name">The source's display name or handle.</param>
/// <param name="Handle">The source's registered handle.</param>
/// <param name="Family">The family of the source, such as Instagram or site.</param>
/// <param name="Status">The source's current availability.</param>
/// <param name="ModelProcessingModeType">The source's model processing policy.</param>
public sealed record PostSearchSource(Guid Id, Guid PostPublisherId, string Name, string Handle, PostSourceFamily Family, PostSourceStatus Status,
    ModelProcessingModeType ModelProcessingModeType);

/// <summary>Represents a post publisher available as a search filter.</summary>
/// <param name="Id">The UUID used in the publisher filters.</param>
/// <param name="Name">The publisher's display name.</param>
public sealed record PostSearchPublisher(Guid Id, string Name);
