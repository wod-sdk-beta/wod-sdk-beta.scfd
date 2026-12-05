using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Search;

/// <summary>Holds the source and publisher filters available to the caller.</summary>
/// <param name="PostSources">Eligible sources, including sources with no collected posts.</param>
/// <param name="PostPublishers">Publishers represented by those sources.</param>
public sealed record PostSearchSources(IReadOnlyList<PostSearchSource> PostSources, IReadOnlyList<PostSearchPublisher> PostPublishers);

/// <summary>Describes one source a caller can select, with its platform and processing settings.</summary>
/// <param name="Id">The UUID used in the source filters.</param>
/// <param name="PostPublisherId">The source's publisher UUID, when assigned.</param>
/// <param name="Name">The source's display name or handle.</param>
/// <param name="Handle">The source's registered handle.</param>
/// <param name="Family">The family of the source, such as Instagram or site.</param>
/// <param name="State">The source's current availability.</param>
/// <param name="ModelProcessing">The source's model processing policy.</param>
public sealed record PostSearchSource(Guid Id, Guid? PostPublisherId, string Name, string Handle, PostSourceFamily Family, PostSourceState State,
    ModelProcessingMode ModelProcessing);

/// <summary>Describes a publisher a caller can select.</summary>
/// <param name="Id">The UUID used in the publisher filters.</param>
/// <param name="Name">The publisher's display name.</param>
public sealed record PostSearchPublisher(Guid Id, string Name);
