using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;

/// <summary>Represents the eligibility criteria stored with a search ranking.</summary>
internal sealed record PostSearchCriteria
{

    [JsonIgnore]
    public string SearchText { get; init; } = string.Empty;

    public PostSearchModeType? ModeType { get; init; }

    // Snapshot JSON keeps these keys flat so existing rankings can still be read.
    public IReadOnlyList<Guid> IncludePostSourceIds { get; init; } = [];
    public IReadOnlyList<Guid> ExcludePostSourceIds { get; init; } = [];
    public IReadOnlyList<Guid> IncludePostPublisherIds { get; init; } = [];
    public IReadOnlyList<Guid> ExcludePostPublisherIds { get; init; } = [];

    public string? Kind { get; init; }
    public string? Tag { get; init; }
    public PostSearchDateFilter? DateFilter { get; init; }
    public RealEstateSearchFilter? RealEstate { get; init; }
}
