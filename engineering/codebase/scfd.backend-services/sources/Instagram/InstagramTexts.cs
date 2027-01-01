using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Holds what the Instagram collection says about a run, a step and an operation.</summary>
internal static class InstagramTexts
{
    /// <summary>Holds the text for a request outside the pipeline's saved profile.</summary>
    internal static readonly ErrorText ProfileMismatch = new("instagram.profile_mismatch",
        "The request must match the publisher profile saved in this pipeline.");

    /// <summary>Holds the text for a saved post limit outside its bounds.</summary>
    internal static readonly ErrorText PostLimitInvalid = new("instagram.post_limit_invalid",
        "The saved Instagram pipeline has an invalid post limit.");

    /// <summary>Holds the text for a continuation that does not read.</summary>
    internal static readonly ErrorText ContinuationInvalid = new("instagram.continuation_invalid",
        "Invalid Instagram continuation state.");

    /// <summary>Holds the text for a request the pace gate turned away.</summary>
    internal static readonly ErrorText RequestNotAdmitted = new("instagram.request_not_admitted",
        "The provider request gate did not admit this request.");

    /// <summary>Holds the text for a run that reached its post limit.</summary>
    internal static readonly ErrorText PostLimitReached = new("instagram.post_limit_reached",
        "Configured post limit reached; older posts were not scanned.");

    /// <summary>Holds the text for a run that reached the page limit first.</summary>
    internal static readonly ErrorText PageLimitReached = new("instagram.page_limit_reached",
        "Provider page safety limit reached before the post budget; older posts were not scanned.");

    /// <summary>Holds the text for records that did not read.</summary>
    internal static readonly ErrorText RecordsSkipped = new("instagram.records_skipped",
        "Some malformed media records were skipped; review the source response.");

    /// <summary>Holds the text for a connection that is not configured.</summary>
    internal static readonly ErrorText NotConfigured = new("instagram.not_configured",
        "Configure the Scfd:Instagram endpoint, token, account ID, API version and request budget.");

    /// <summary>Holds the text for a configured connection.</summary>
    internal static readonly ErrorText CredentialsAvailable = new("instagram.credentials_available",
        "Configured credentials are available.");

    /// <summary>Holds the text for a saved publisher or page size the provider cannot serve.</summary>
    internal static readonly ErrorText RequestInvalid = new("instagram.request_invalid",
        "The saved Instagram pipeline needs a valid publisher and a page size from 1 to 50.");

    /// <summary>Holds the text for an app quota that paused the queue.</summary>
    internal static readonly ErrorText QuotaPaused = new("instagram.quota_paused",
        "Meta app quota reached {percent}%. Pausing queued requests for at least 5 minutes.");

    /// <summary>Holds the text for a provider's sentence followed by Meta's error code.</summary>
    internal static readonly ErrorText MetaErrorCode = new("instagram.meta_error_code",
        "{message} Meta error code {code}.");
}
