using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the texts of the rules of a <see cref="SubscriptionSelector"/>.</summary>
public static class SelectorErrorTexts
{
    /// <summary>Holds the text for a subject type that does not exist.</summary>
    public static readonly ErrorText SubjectTypeUnknown = new("selectors.subject_type_unknown",
        "Subject type '{SubjectType}' is not one of {Allowed}.");

    /// <summary>Holds the text for too many domains.</summary>
    public static readonly ErrorText TooManyDomains = new("selectors.too_many_domains",
        "A selector names at most {MaxCount} domains.");

    /// <summary>Holds the text for a domain key of the wrong form.</summary>
    public static readonly ErrorText DomainKeyMalformed = new("selectors.domain_key_malformed",
        "Domain key '{DomainKey}' is not a taxonomy key: lowercase words joined by '-' and '/'.");

    /// <summary>Holds the text for too many exceptions of one domain.</summary>
    public static readonly ErrorText TooManyExceptions = new("selectors.too_many_exceptions",
        "Domain '{DomainKey}' names at most {MaxCount} exceptions.");

    /// <summary>Holds the text for an exception of the wrong form.</summary>
    public static readonly ErrorText ExceptionMalformed = new("selectors.exception_malformed",
        "Exception '{Except}' is not a taxonomy key: lowercase words joined by '-' and '/'.");

    /// <summary>Holds the text for an exception outside its domain.</summary>
    public static readonly ErrorText ExceptionOutsideDomain = new("selectors.exception_outside_domain",
        "Exception '{Except}' is not strictly under domain '{DomainKey}'.");

    /// <summary>Holds the text for too many topics.</summary>
    public static readonly ErrorText TooManyTopics = new("selectors.too_many_topics",
        "A selector names at most {MaxCount} topics.");

    /// <summary>Holds the text for too many excluded topics.</summary>
    public static readonly ErrorText TooManyExcludedTopics = new("selectors.too_many_excluded_topics",
        "A selector excludes at most {MaxCount} topics.");

    /// <summary>Holds the text for a topic of the wrong form, named or excluded.</summary>
    public static readonly ErrorText TopicMalformed = new("selectors.topic_malformed",
        "Topic '{Topic}' is not a lowercase word, or words joined by '-', of at most {MaxLength} characters.");

    /// <summary>Holds the text for too many excluded domains.</summary>
    public static readonly ErrorText TooManyExcludedDomains = new("selectors.too_many_excluded_domains",
        "A selector excludes at most {MaxCount} domains.");

    /// <summary>Holds the text for an excluded domain key of the wrong form.</summary>
    public static readonly ErrorText ExcludedDomainMalformed = new("selectors.excluded_domain_malformed",
        "Excluded domain key '{DomainKey}' is not a taxonomy key: lowercase words joined by '-' and '/'.");

    /// <summary>Holds the text for too many excluded timeframes.</summary>
    public static readonly ErrorText TooManyExcludedTimeframes = new("selectors.too_many_excluded_timeframes",
        "A selector excludes at most {MaxCount} timeframes.");

    /// <summary>Holds the text for a timeframe that does not exist.</summary>
    public static readonly ErrorText TimeframeUnknown = new("selectors.timeframe_unknown",
        "Timeframe '{Timeframe}' is not one of {Allowed}.");

    /// <summary>Holds the text for too many refs in the include list.</summary>
    public static readonly ErrorText TooManyIncludedRefs = new("selectors.too_many_included_refs",
        "The include list names at most {MaxCount} source refs.");

    /// <summary>Holds the text for too many refs in the exclude list.</summary>
    public static readonly ErrorText TooManyExcludedRefs = new("selectors.too_many_excluded_refs",
        "The exclude list names at most {MaxCount} source refs.");

    /// <summary>Holds the text for a source ref with no id or more than one.</summary>
    public static readonly ErrorText RefTargetCount = new("selectors.ref_target_count",
        "A source ref names exactly one of contentPublisherId, contentSourceId or pipelineId.");

    /// <summary>Holds the text for a context on an excluded source ref.</summary>
    public static readonly ErrorText ExcludedRefContext = new("selectors.excluded_ref_context",
        "An excluded source ref carries no context.");

    /// <summary>Holds the text for too many context pairs on one source ref.</summary>
    public static readonly ErrorText TooManyContextPairs = new("selectors.too_many_context_pairs",
        "A source ref's context holds at most {MaxCount} pairs.");

    /// <summary>Holds the text for a blank or overlong context key.</summary>
    public static readonly ErrorText ContextKeyLength = new("selectors.context_key_length",
        "Context key '{ContextKey}' must be 1 to {MaxLength} characters.");

    /// <summary>Holds the text for a missing or overlong context value.</summary>
    public static readonly ErrorText ContextValueTooLong = new("selectors.context_value_too_long",
        "The value of context key '{ContextKey}' must be at most {MaxLength} characters.");
}
