using WoW.Two.Sdk.Beta.Be.Foundation.Errors;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Search, general filters and order for the posts of one source that the AI passes processed; the same
/// request shape as <see cref="SourcePostQuery"/>, with <see cref="SourcePostFilterKeys.Type"/> naming the entity type.</summary>
public sealed record SourceProcessedQuery
{
    /// <summary>The page size when none is asked for.</summary>
    public const int DefaultLimit = 30;

    /// <summary>The largest page.</summary>
    public const int MaxLimit = SourcePostQuery.MaxLimit;

    /// <summary>Gets the case-insensitive text to find in the post's title or text.</summary>
    public string? Search { get; init; }

    /// <summary>Gets the selected values per filter key (<see cref="SourcePostFilterKeys"/>). Values in one key combine
    /// with OR, keys with AND; an empty list means no filter, and an unknown key is ignored and echoed back.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Filters { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Gets the order (<see cref="SourcePostSorts"/>), newest first; none means <see cref="SourcePostSorts.Posted"/>.</summary>
    public string? Sort { get; init; }

    /// <summary>Gets the page size, 1 to <see cref="MaxLimit"/>.</summary>
    public int Limit { get; init; } = DefaultLimit;

    /// <summary>Gets the cursor a previous page of the same source, search, filters and order returned.</summary>
    public string? Cursor { get; init; }
}

/// <summary>A page of a source's processed posts.</summary>
/// <param name="Items">The posts, in the selected order.</param>
/// <param name="NextCursor">The cursor of the next page, or null at the end.</param>
/// <param name="Matched">How many processed posts match the search and the filters.</param>
/// <param name="Total">How many processed posts the source has, with no search and no filter.</param>
/// <param name="Ignored">The filter keys the query did not know, ignored.</param>
/// <param name="Facets">The facet choices counted across all pages.</param>
public sealed record SourceProcessedPage(IReadOnlyList<SourceProcessedPostModel> Items, string? NextCursor, int Matched, int Total,
    IReadOnlyList<string> Ignored, IReadOnlyList<SourcePostFacet> Facets);

/// <summary>Holds the rules every form of the processed read shares.</summary>
public static class SourceProcessedQueryRules
{
    /// <summary>Holds the entity types a tags answer names beyond the post kinds; the type facet lists them after the kinds.</summary>
    public static IReadOnlyList<string> UnclassifiedTypes { get; } = ["none", "unsure"];

    /// <summary>Builds the <c>NotFound</c> error of a post a source does not show as processed.</summary>
    /// <param name="sourceId">The source.</param>
    /// <param name="postId">The post.</param>
    /// <returns>The error.</returns>
    public static AppError PostNotFound(Guid sourceId, Guid postId) =>
        AppErrorFactory.NotFound($"Source {sourceId} shows no processed post {postId}.");
}
