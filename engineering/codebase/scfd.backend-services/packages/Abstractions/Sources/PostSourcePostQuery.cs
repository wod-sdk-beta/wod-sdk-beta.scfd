namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Search, general filters and order for one source's posts.</summary>
public sealed record PostSourcePostQuery
{
    /// <summary>The initial and minimum adaptive batch used by the console.</summary>
    public const int DefaultLimit = 30;

    /// <summary>The largest continuation page.</summary>
    public const int MaxLimit = 90;

    /// <summary>Gets the case-insensitive text to find in the post's title or text.</summary>
    public string? Search { get; init; }

    /// <summary>Gets the selected values per filter key (<see cref="PostSourcePostFilterKeys"/>). Values in one key combine
    /// with OR, keys with AND; an empty list means no filter, and an unknown key is ignored and echoed back.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Filters { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Gets the maximum number of results to return.</summary>
    public int Limit { get; init; } = DefaultLimit;

    /// <summary>Gets the continuation token returned for the same source, search, filters and order.</summary>
    public string? Cursor { get; init; }

    /// <summary>Gets the order (<see cref="PostSourcePostSorts"/>), newest first; none means <see cref="PostSourcePostSorts.Posted"/>.</summary>
    public string? Sort { get; init; }

    /// <summary>Gets an optional exact post ID for reading that post's source-specific summary.</summary>
    public Guid? PostId { get; init; }
}

/// <summary>A choice exposed by a source's facet definition.</summary>
/// <param name="Value">The stable value to send when selected.</param>
/// <param name="Label">The name shown to the operator.</param>
public sealed record PostSourcePostFilterOption(string Value, string Label);

/// <summary>Declares a facet over stored posts. Empty options are discovered from the source's posts.</summary>
/// <param name="Key">The stable facet identifier.</param>
/// <param name="Label">The name shown to the operator.</param>
/// <param name="Options">Known choices, including choices whose current count is zero.</param>
public sealed record PostSourcePostFilterDefinition(string Key, string Label, IReadOnlyList<PostSourcePostFilterOption> Options);

/// <summary>The available choices and counts for one facet.</summary>
/// <param name="Key">The stable facet identifier.</param>
/// <param name="Label">The name shown to the operator.</param>
/// <param name="Options">Choices counted under the search and every other selected facet, in a fixed order.</param>
public sealed record PostSourcePostFacet(string Key, string Label, IReadOnlyList<PostSourcePostFacetOption> Options);

/// <summary>One facet choice with its server-computed count.</summary>
/// <param name="Value">The value to send when selected.</param>
/// <param name="Label">The name shown to the operator.</param>
/// <param name="Count">The number of matching posts before pagination.</param>
public sealed record PostSourcePostFacetOption(string Value, string Label, int Count);

/// <summary>A page of a source's matching posts with counts for the full search.</summary>
/// <param name="Items">The matching posts, in the selected order.</param>
/// <param name="NextCursor">The next page token, or null at the end.</param>
/// <param name="Matched">The number of posts matching the search and the filters.</param>
/// <param name="Total">The number of the source's posts with no search and no filter.</param>
/// <param name="Ignored">The filter keys the query did not know, ignored.</param>
/// <param name="Facets">The facet choices counted across all pages.</param>
public sealed record PostSourcePostPage(IReadOnlyList<PostSourcePostModel> Items, string? NextCursor, int Matched, int Total,
    IReadOnlyList<string> Ignored, IReadOnlyList<PostSourcePostFacet> Facets)
{
    /// <summary>Gets the page size to use for a first or slow continuation read.</summary>
    public int DefaultPageSize => PostSourcePostQuery.DefaultLimit;

    /// <summary>Gets the upper bound for faster continuation reads.</summary>
    public int MaxPageSize => PostSourcePostQuery.MaxLimit;
}

/// <summary>Stable identifiers of the general filter set shared by the Posts and Processed queries.</summary>
public static class PostSourcePostFilterKeys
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

/// <summary>The orders of the Posts and Processed queries, each newest first.</summary>
public static class PostSourcePostSorts
{
    /// <summary>The publisher's date, falling back to first collected. The default.</summary>
    public const string Posted = "posted";
    /// <summary>First collected.</summary>
    public const string Collected = "collected";
    /// <summary>When the post went gone at the source; live posts follow the gone ones.</summary>
    public const string Deleted = "deleted";

    /// <summary>Gets every order.</summary>
    public static IReadOnlyList<string> All { get; } = [Posted, Collected, Deleted];
}
