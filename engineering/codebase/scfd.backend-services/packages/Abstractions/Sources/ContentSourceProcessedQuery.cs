using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a query for a source's model-processed posts.</summary>
public sealed record ContentSourceProcessedQuery
{
    /// <summary>Holds the default number of processed posts per page.</summary>
    public const int DefaultLimit = 30;

    /// <summary>Holds the maximum number of processed posts per page.</summary>
    public const int MaxLimit = ContentSourcePostQuery.MaxLimit;

    /// <summary>Gets the case-insensitive text to find in the post's title or text.</summary>
    public string? Search { get; init; }

    /// <summary>Gets the selected values per filter key (<see cref="ContentSourcePostFilterKeys"/>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Filters { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Gets the order (<see cref="ContentSourcePostSortType"/>); none means <c>Posted</c>.</summary>
    public ContentSourcePostSortType? SortType { get; init; }

    /// <summary>Gets the requested page size.</summary>
    public int Limit { get; init; } = DefaultLimit;

    /// <summary>Gets the cursor a previous page of the same source, search, filters and order returned.</summary>
    public string? Cursor { get; init; }
}

/// <summary>Represents a page of a source's model-processed posts.</summary>
/// <param name="Items">The posts, in the selected order.</param>
/// <param name="NextCursor">The cursor of the next page, or null at the end.</param>
/// <param name="Matched">How many processed posts match the search and the filters.</param>
/// <param name="Total">How many processed posts the source has, with no search and no filter.</param>
/// <param name="Ignored">The filter keys the query did not know, ignored.</param>
/// <param name="Facets">The facet choices counted across all pages.</param>
public sealed record ContentSourceProcessedPage(
    IReadOnlyList<ContentSourceProcessedPostModel> Items,
    string? NextCursor,
    int Matched,
    int Total,
    IReadOnlyList<string> Ignored,
    IReadOnlyList<ContentSourcePostFacet> Facets);

/// <summary>Holds the rules every form of the processed read shares.</summary>
public static class ContentSourceProcessedQueryRules
{
    /// <summary>Holds the subject types a tags answer names beyond the post kinds.</summary>
    public static IReadOnlyList<string> UnclassifiedTypes { get; } = ["none", "unsure"];

    /// <summary>Builds the <c>NotFound</c> error of a post a source does not show as processed.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="postId">The post.</param>
    /// <returns>The error.</returns>
    public static AppError PostNotFound(Guid contentSourceId, Guid postId)
    {
        return ContentSourceQueryErrorTexts.ProcessedPostNotFound.ToError(AppErrorType.NotFound,
            [("contentSourceId", contentSourceId), ("postId", postId)]);
    }
}
