using WoD.Sdk.Beta.Be.Foundation.Paging;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Search;

/// <summary>Represents a query for matching posts.</summary>
public sealed record PostSearchQuery : IIndexedPagination
{
    /// <summary>Holds the longest search text a new search takes.</summary>
    public const int MaxSearchTextLength = 400;

    /// <summary>Holds the longest tag key a new search filters by.</summary>
    public const int MaxTagLength = 200;

    /// <summary>Gets the search terms or question for a new search.</summary>
    public string? SearchText { get; init; }

    /// <summary>Gets the ranking mode for a new search.</summary>
    public PostSearchModeType? ModeType { get; init; }

    /// <summary>Gets the source and content publisher restrictions.</summary>
    public PostSearchSourceFilter ContentSourceFilter { get; init; } = new();

    /// <summary>Gets the optional post kind or tagged type, such as <c>event</c> or <c>listing</c>.</summary>
    public PostSearchType? Type { get; init; }

    /// <summary>Gets the optional exact tag key, such as <c>domain:style-fashion</c>.</summary>
    public string? Tag { get; init; }

    /// <summary>Gets the inclusive calendar-day filter.</summary>
    public PostSearchDateFilter? DateFilter { get; init; }

    /// <summary>Gets the requested page size.</summary>
    public required int PageSize { get; init; }

    /// <summary>Gets the page index.</summary>
    /// <remarks>Page indices start at zero.</remarks>
    public int PageToken { get; init; }

    /// <summary>Gets the saved search ID used to read a page of an existing ranking.</summary>
    public Guid? SearchId { get; init; }

    /// <summary>Gets whether a new AI search should generate a cited answer in addition to ranked posts.</summary>
    public bool ShouldIncludeAnswer { get; init; }

    /// <inheritdoc />
    int IIndexedPagination.PageIndex => PageToken;

    /// <inheritdoc />
    int? IIndexedPagination.RequestedPageSize => PageSize;
}
