namespace WoD.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents the included and excluded sources and content publishers for a new search.</summary>
public sealed record PostSearchSourceFilter
{
    /// <summary>Gets the allowed sources. Both include dimensions must match when present.</summary>
    public IReadOnlyList<Guid> IncludeContentSourceIds { get; init; } = [];

    /// <summary>Gets the excluded sources.</summary>
    public IReadOnlyList<Guid> ExcludeContentSourceIds { get; init; } = [];

    /// <summary>Gets the allowed content publishers.</summary>
    public IReadOnlyList<Guid> IncludeContentPublisherIds { get; init; } = [];

    /// <summary>Gets the excluded content publishers.</summary>
    public IReadOnlyList<Guid> ExcludeContentPublisherIds { get; init; } = [];
}
