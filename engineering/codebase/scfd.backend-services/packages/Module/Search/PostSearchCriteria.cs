using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

/// <summary>Represents the eligibility criteria stored with a search ranking.</summary>
internal sealed record PostSearchCriteria
{
    public required Guid ContainerId { get; init; }

    [JsonIgnore]
    public string SearchText { get; init; } = string.Empty;

    public PostSearchMode? Mode { get; init; }

    // Snapshot JSON keeps these keys flat so existing rankings can still be read.
    public IReadOnlyList<Guid> IncludeSourceIds { get; init; } = [];
    public IReadOnlyList<Guid> ExcludeSourceIds { get; init; } = [];
    public IReadOnlyList<Guid> IncludeSourceGroupIds { get; init; } = [];
    public IReadOnlyList<Guid> ExcludeSourceGroupIds { get; init; } = [];

    public string? Kind { get; init; }
    public string? Tag { get; init; }
    public PostSearchDateFilter? DateFilter { get; init; }
    public RealEstateSearchFilter? RealEstate { get; init; }
}
