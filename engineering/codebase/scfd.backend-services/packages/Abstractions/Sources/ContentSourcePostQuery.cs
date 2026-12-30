using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a query for a source's posts.</summary>
public sealed record ContentSourcePostQuery
{
    /// <summary>Holds the default number of posts per page.</summary>
    public const int DefaultLimit = 30;

    /// <summary>Holds the maximum number of posts per continuation page.</summary>
    public const int MaxLimit = 90;

    /// <summary>Holds the longest search text.</summary>
    public const int MaxSearchLength = 200;

    /// <summary>Holds the longest cursor.</summary>
    public const int MaxCursorLength = 1024;

    /// <summary>Holds the most filter keys.</summary>
    public const int MaxFilters = 16;

    /// <summary>Holds the longest filter key.</summary>
    public const int MaxFilterKeyLength = 40;

    /// <summary>Holds the most values of one filter.</summary>
    public const int MaxFilterValues = 50;

    /// <summary>Holds the longest filter value.</summary>
    public const int MaxFilterValueLength = 200;

    /// <summary>Gets the case-insensitive text to find in the post's title or text.</summary>
    public string? Search { get; init; }

    /// <summary>Gets the selected values per filter key (<see cref="ContentSourcePostFilterKeys"/>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Filters { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Gets the maximum number of results to return.</summary>
    public int Limit { get; init; } = DefaultLimit;

    /// <summary>Gets the continuation token returned for the same source, search, filters and order.</summary>
    public string? Cursor { get; init; }

    /// <summary>Gets the order (<see cref="ContentSourcePostSortType"/>); none means <c>Posted</c>.</summary>
    public ContentSourcePostSortType? SortType { get; init; }

    /// <summary>Gets an optional exact post ID for reading that post's source-specific summary.</summary>
    public Guid? PostId { get; init; }
}

/// <summary>Represents an available value of a source facet.</summary>
/// <param name="Value">The stable value to send when selected.</param>
/// <param name="Label">The name shown to the operator.</param>
public sealed record ContentSourcePostFilterOption(string Value, LocalizedText Label);

/// <summary>Represents a source's facet definition.</summary>
/// <param name="Key">The stable facet identifier.</param>
/// <param name="Label">The name shown to the operator.</param>
/// <param name="Options">Known choices, including choices whose current count is zero.</param>
public sealed record ContentSourcePostFilterDefinition(
    string Key,
    LocalizedText Label,
    IReadOnlyList<ContentSourcePostFilterOption> Options);

/// <summary>Represents the available choices and counts for one facet.</summary>
/// <param name="Key">The stable facet identifier.</param>
/// <param name="Label">The name shown to the operator.</param>
/// <param name="Options">Choices counted under the search and every other selected facet, in a fixed order.</param>
public sealed record ContentSourcePostFacet(
    string Key,
    LocalizedText Label,
    IReadOnlyList<ContentSourcePostFacetOption> Options);

/// <summary>Represents a facet choice and its count of matching posts.</summary>
/// <param name="Value">The value to send when selected.</param>
/// <param name="Label">The name shown to the operator.</param>
/// <param name="Count">The number of matching posts before pagination.</param>
public sealed record ContentSourcePostFacetOption(
    string Value,
    LocalizedText Label,
    int Count);

/// <summary>Represents a page of a source's matching posts and search counts.</summary>
/// <param name="Items">The matching posts, in the selected order.</param>
/// <param name="NextCursor">The next page token, or null at the end.</param>
/// <param name="Matched">The number of posts matching the search and the filters.</param>
/// <param name="Total">The number of the source's posts with no search and no filter.</param>
/// <param name="Ignored">The filter keys the query did not know, ignored.</param>
/// <param name="Facets">The facet choices counted across all pages.</param>
public sealed record ContentSourcePostPage(
    IReadOnlyList<ContentSourcePostModel> Items,
    string? NextCursor,
    int Matched,
    int Total,
    IReadOnlyList<string> Ignored,
    IReadOnlyList<ContentSourcePostFacet> Facets)
{
    /// <summary>Gets the page size to use for a first or slow continuation read.</summary>
    public int DefaultPageSize => ContentSourcePostQuery.DefaultLimit;

    /// <summary>Gets the upper bound for faster continuation reads.</summary>
    public int MaxPageSize => ContentSourcePostQuery.MaxLimit;
}

/// <summary>Stable identifiers of the general filter set shared by the Posts and Processed queries.</summary>
public static class ContentSourcePostFilterKeys
{
    /// <summary>Post kind on Posts, subject type on Processed.</summary>
    public const string Type = "type";
    /// <summary>SCFD section, or the publisher category where the source declares one.</summary>
    public const string Section = "section";
    /// <summary>Language of the source post.</summary>
    public const string Language = "language";
    /// <summary>Whether the post is live or gone at the source.</summary>
    public const string Availability = "availability";
    /// <summary>The adapter-declared publisher category facet whose values feed <see cref="Section"/>.</summary>
    public const string PublisherCategory = "publisherCategory";

    /// <summary>Gets the keys the queries filter and facet on, in facet order.</summary>
    public static IReadOnlyList<string> All { get; } = [Type, Section, Language, Availability];
}
