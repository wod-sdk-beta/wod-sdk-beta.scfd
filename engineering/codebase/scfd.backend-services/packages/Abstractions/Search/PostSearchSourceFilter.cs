namespace WoW.Two.Sdk.Beta.Be.Harvest.Search;

/// <summary>Represents the included and excluded sources and source groups for a new search.</summary>
public sealed record PostSearchSourceFilter
{
    /// <summary>Gets the allowed sources. Both include dimensions must match when present.</summary>
    public IReadOnlyList<Guid> IncludeSourceIds { get; init; } = [];

    /// <summary>Gets the excluded sources.</summary>
    public IReadOnlyList<Guid> ExcludeSourceIds { get; init; } = [];

    /// <summary>Gets the allowed source groups.</summary>
    public IReadOnlyList<Guid> IncludeSourceGroupIds { get; init; } = [];

    /// <summary>Gets the excluded source groups.</summary>
    public IReadOnlyList<Guid> ExcludeSourceGroupIds { get; init; } = [];
}
