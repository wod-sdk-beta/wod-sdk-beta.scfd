using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Search;

/// <summary>Holds the error texts of the post search.</summary>
public static class PostSearchErrorTexts
{
    /// <summary>Holds the text for a date filter whose fields repeat.</summary>
    public static readonly ErrorText DateFilterRepeated = new("search.date_filter_repeated",
        "Send one date filter with one value per field.");

    /// <summary>Holds the text for a new search that asks for a later page.</summary>
    public static readonly ErrorText NewSearchPageToken = new("search.page_token_not_first",
        "A new search starts at page token {ComparisonValue}. Later pages require a search ID.");

    /// <summary>Holds the text for a search text with a character no text holds.</summary>
    public static readonly ErrorText TextUnreadable = new("search.text_unreadable",
        "Remove the invalid characters from the search text.");

    /// <summary>Holds the text for an answer asked of a search that is not an AI one.</summary>
    public static readonly ErrorText AnswersNeedAiMode = new("search.answers_need_ai_mode", "Answers require AI mode.");

    /// <summary>Holds the text for an unknown post kind.</summary>
    public static readonly ErrorText KindInvalid = new("search.kind_invalid", "The post kind is invalid.");

    /// <summary>Holds the text for a source or publisher filter with an empty ID or no list.</summary>
    public static readonly ErrorText FilterIdsInvalid = new("search.filter_ids_invalid",
        "Source and publisher filters must contain valid IDs.");

    /// <summary>Holds the text for a source or publisher that a search both includes and excludes.</summary>
    public static readonly ErrorText FilterContradicts = new("search.filter_contradicts",
        "A source or content publisher cannot be both included and excluded.");

    /// <summary>Holds the text for a listing search over event dates.</summary>
    public static readonly ErrorText ListingEventDate = new("search.listing_event_date",
        "Use a post or collection date range.");

    /// <summary>Holds the text for a date filter without a known date field.</summary>
    public static readonly ErrorText DateTypeUnknown = new("search.date_type_unknown",
        "Choose postDate, collectedDate or eventDate for dateFilter.type.");

    /// <summary>Holds the text for a date range without a bound.</summary>
    public static readonly ErrorText DateRangeEmpty = new("search.date_range_empty",
        "A date range needs a start or end.");

    /// <summary>Holds the text for a date range that ends before it starts.</summary>
    public static readonly ErrorText DateRangeReversed = new("search.date_range_reversed",
        "A date range must be in chronological order.");

    /// <summary>Holds the text for a saved page read with inputs of a new search.</summary>
    public static readonly ErrorText SavedPageTakesNoFilters = new("search.saved_page_takes_no_filters",
        "Read a saved search with its search ID, page token and optional page size.");

    /// <summary>Holds the text for a search ID that names no saved search this request can read.</summary>
    public static readonly ErrorText SavedSearchUnavailable = new("search.saved_search_unavailable",
        "The search ID is invalid or expired for this scope.");

    /// <summary>Holds the text for an AI search on a host that runs none.</summary>
    public static readonly ErrorText AiNotConfigured = new("search.ai_not_configured", "AI search is not configured.");

    /// <summary>Holds the text for an AI search with no budget left.</summary>
    public static readonly ErrorText BudgetExhausted = new("search.budget_exhausted", "The model budget is exhausted.");

    /// <summary>Holds the text for a ranking the model did not score whole.</summary>
    public static readonly ErrorText ScoresInvalid = new("search.scores_invalid",
        "The model did not return valid scores for every search batch.");

    /// <summary>Holds the text for an answer the model did not ground in the posts.</summary>
    public static readonly ErrorText AnswerInvalid = new("search.answer_invalid",
        "The model returned no valid grounded answer.");
}
