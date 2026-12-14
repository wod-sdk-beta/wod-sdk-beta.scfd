using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Search;

/// <summary>Represents the eligibility criteria stored with a search ranking.</summary>
internal sealed record PostSearchCriteria
{

    [JsonIgnore]
    public string SearchText { get; init; } = string.Empty;

    public PostSearchModeType? ModeType { get; init; }

    // Snapshot JSON keeps these keys flat so existing rankings can still be read.
    public IReadOnlyList<Guid> IncludeContentSourceIds { get; init; } = [];
    public IReadOnlyList<Guid> ExcludeContentSourceIds { get; init; } = [];
    public IReadOnlyList<Guid> IncludeContentPublisherIds { get; init; } = [];
    public IReadOnlyList<Guid> ExcludeContentPublisherIds { get; init; } = [];

    public string? Kind { get; init; }
    public string? Tag { get; init; }
    public PostSearchDateFilter? DateFilter { get; init; }
    public RealEstateSearchFilter? RealEstate { get; init; }
}
