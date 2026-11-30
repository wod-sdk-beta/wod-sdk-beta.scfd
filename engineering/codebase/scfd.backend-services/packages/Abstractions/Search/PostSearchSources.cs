using WoW.Two.Sdk.Beta.Be.Harvest.Sources;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Search;

/// <summary>Holds the source and group filters available to the caller.</summary>
/// <param name="Sources">Eligible sources, including sources with no harvested posts.</param>
/// <param name="Groups">Groups represented by those sources.</param>
public sealed record PostSearchSources(IReadOnlyList<PostSearchSource> Sources, IReadOnlyList<PostSearchSourceGroup> Groups);

/// <summary>Describes one source a caller can select, with its platform and processing settings.</summary>
/// <param name="Id">The UUID used in the source filters.</param>
/// <param name="GroupId">The source's group UUID, when assigned.</param>
/// <param name="Name">The source's display name or handle.</param>
/// <param name="Handle">The source's registered handle.</param>
/// <param name="Family">The family of the source, such as Instagram or site.</param>
/// <param name="State">The source's current availability.</param>
/// <param name="ModelProcessing">The source's model processing policy.</param>
public sealed record PostSearchSource(Guid Id, Guid? GroupId, string Name, string Handle, SourceFamily Family, SourceState State,
    ModelProcessingMode ModelProcessing);

/// <summary>Describes a group a caller can select.</summary>
/// <param name="Id">The UUID used in the group filters.</param>
/// <param name="Name">The group's display name.</param>
public sealed record PostSearchSourceGroup(Guid Id, string Name);
