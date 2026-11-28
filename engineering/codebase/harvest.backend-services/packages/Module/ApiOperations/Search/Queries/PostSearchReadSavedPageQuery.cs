using WoW.Two.Sdk.Beta.Be.Foundation.Paging;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Mediator.Cqrs;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Search.Queries;

/// <summary>Represents a query to read a numbered page from a saved post search.</summary>
internal sealed record PostSearchReadSavedPageQuery : IQuery<AppResult<PostSearchResult>>, IIndexedPagination
{
    /// <summary>Gets the container that owns the saved search.</summary>
    public required Guid ContainerId { get; init; }

    /// <summary>Gets the saved search identifier.</summary>
    public required Guid SearchId { get; init; }

    /// <summary>Gets the zero-based page index.</summary>
    public required int PageToken { get; init; }

    /// <summary>Gets the requested page size override. Absence reuses the saved size.</summary>
    public int? PageSize { get; init; }

    /// <summary>Gets the listing type of the route serving the saved page.</summary>
    public RealEstateListingType? ListingType { get; init; }

    /// <summary>Gets the resolved caller for access checks.</summary>
    public Caller? Caller { get; init; }

    /// <summary>Gets whether the request included fields specific to a new search.</summary>
    public required bool HasInitialSearchInputs { get; init; }

    /// <summary>Gets whether a scalar date filter field was supplied more than once.</summary>
    public required bool HasRepeatedDateFields { get; init; }

    /// <inheritdoc />
    int IIndexedPagination.PageIndex => PageToken;

    /// <inheritdoc />
    int? IIndexedPagination.RequestedPageSize => PageSize;
}
