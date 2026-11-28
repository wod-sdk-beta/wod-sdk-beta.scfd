using WoW.Two.Sdk.Beta.Be.Foundation.Paging.Models;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;

/// <summary>Represents a query to start a ranked post search with an explicit mode and page size.</summary>
internal sealed record PostSearchStartQuery : IQuery<AppResult<PostSearchResult>>
{
    /// <summary>Gets the container to search.</summary>
    public required Guid ContainerId { get; init; }

    /// <summary>Gets the text to search for.</summary>
    public required string SearchText { get; init; }

    /// <summary>Gets the ranking mode.</summary>
    public required PostSearchMode Mode { get; init; }

    /// <summary>Gets the requested page index and effective size.</summary>
    public required IndexedPaginationModel Pagination { get; init; }

    /// <summary>Gets whether the AI search should generate an answer.</summary>
    public required bool IncludeAnswer { get; init; }

    /// <inheritdoc cref="PostSearchQuery.SourceFilter"/>
    public required PostSearchSourceFilter SourceFilter { get; init; }

    /// <inheritdoc cref="PostSearchQuery.Kind"/>
    public PostSearchKind? Kind { get; init; }

    /// <inheritdoc cref="PostSearchQuery.Tag"/>
    public string? Tag { get; init; }

    /// <inheritdoc cref="PostSearchQuery.DateFilter"/>
    public PostSearchDateFilter? DateFilter { get; init; }

    /// <summary>Gets the filters selected by a real-estate route.</summary>
    public RealEstateSearchFilter? RealEstate { get; init; }

    /// <summary>Gets the resolved caller for access checks.</summary>
    public Caller? Caller { get; init; }

    /// <summary>Gets whether a scalar date filter field was supplied more than once.</summary>
    public required bool HasRepeatedDateFields { get; init; }
}
