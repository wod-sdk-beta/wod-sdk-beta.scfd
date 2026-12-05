namespace WoW.Two.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents the included and excluded sources and post publishers for a new search.</summary>
public sealed record PostSearchSourceFilter
{
    /// <summary>Gets the allowed sources. Both include dimensions must match when present.</summary>
    public IReadOnlyList<Guid> IncludePostSourceIds { get; init; } = [];

    /// <summary>Gets the excluded sources.</summary>
    public IReadOnlyList<Guid> ExcludePostSourceIds { get; init; } = [];

    /// <summary>Gets the allowed post publishers.</summary>
    public IReadOnlyList<Guid> IncludePostPublisherIds { get; init; } = [];

    /// <summary>Gets the excluded post publishers.</summary>
    public IReadOnlyList<Guid> ExcludePostPublisherIds { get; init; } = [];
}
