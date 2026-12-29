using WoD.Sdk.Beta.Be.Foundation.Paging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Models;

/// <summary>Represents which page of a saved search a caller asks for, as sent.</summary>
internal sealed record PostSearchSavedPage : IIndexedPagination
{
    /// <summary>Gets the saved search identifier.</summary>
    public required Guid SearchId { get; init; }

    /// <summary>Gets the zero-based page index.</summary>
    public required int PageToken { get; init; }

    /// <summary>Gets the requested page size override. Absence reuses the saved size.</summary>
    public int? PageSize { get; init; }

    /// <summary>Gets whether the request included fields specific to a new search.</summary>
    public required bool HasInitialSearchInputs { get; init; }

    /// <summary>Gets whether a scalar date filter field was supplied more than once.</summary>
    public required bool HasRepeatedDateFields { get; init; }

    /// <inheritdoc />
    int IIndexedPagination.PageIndex => PageToken;

    /// <inheritdoc />
    int? IIndexedPagination.RequestedPageSize => PageSize;
}
