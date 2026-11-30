using WoW.Two.Sdk.Beta.Be.Foundation.Paging;
using WoW.Two.Sdk.Beta.Be.Harvest.Domain.Search.Enums;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Search;

/// <summary>Searches current posts inside one container.</summary>
public sealed record PostSearchQuery : IIndexedPagination
{
    /// <summary>Gets the container to search.</summary>
    public required Guid ContainerId { get; init; }

    /// <summary>Gets the search terms or question for a new search.</summary>
    public string? SearchText { get; init; }

    /// <summary>Gets the ranking mode for a new search. Defaults to text.</summary>
    public PostSearchMode? Mode { get; init; }

    /// <summary>Gets the source and source group restrictions.</summary>
    public PostSearchSourceFilter SourceFilter { get; init; } = new();

    /// <summary>Gets the optional post kind or tagged type, such as <c>event</c> or <c>listing</c>.</summary>
    public PostSearchKind? Kind { get; init; }

    /// <summary>Gets the optional exact tag key, such as <c>domain:style-fashion</c>.</summary>
    public string? Tag { get; init; }

    /// <summary>Gets the calendar-day filter, which also determines the order of the results.</summary>
    public PostSearchDateFilter? DateFilter { get; init; }

    /// <summary>Gets the page size, from 1 to 500. Use the previous result's page size to continue its page boundaries.</summary>
    public required int PageSize { get; init; }

    /// <summary>Gets the zero-based page index. The first page is 0.</summary>
    public int PageToken { get; init; }

    /// <summary>Gets the saved search ID used to read a page of an existing ranking.</summary>
    public Guid? SearchId { get; init; }

    /// <summary>Gets whether a new AI search should generate a cited answer in addition to ranked posts.</summary>
    public bool IncludeAnswer { get; init; }

    /// <inheritdoc />
    int IIndexedPagination.PageIndex => PageToken;

    /// <inheritdoc />
    int? IIndexedPagination.RequestedPageSize => PageSize;
}
