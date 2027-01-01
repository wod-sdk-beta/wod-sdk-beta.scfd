using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Holds the texts of the post, capture, observation and merge errors.</summary>
public static class PostErrorTexts
{
    /// <summary>Holds the text for an unknown post.</summary>
    public static readonly ErrorText NotFound = new("posts.not_found", "Post not found.");

    /// <summary>Holds the text for a capture of an unknown source.</summary>
    public static readonly ErrorText SourceNotFound = new("posts.source_not_found", "Source not found.");

    /// <summary>Holds the text for a capture whose run is of another source.</summary>
    public static readonly ErrorText CaptureRunForeign = new("posts.capture_run_foreign",
        "The capture's run must belong to its source.");

    /// <summary>Holds the text for an observation whose run is of another source.</summary>
    public static readonly ErrorText ObservationRunForeign = new("posts.observation_run_foreign",
        "The observation's run must belong to its source.");

    /// <summary>Holds the text for an observation of a link the source has not seen.</summary>
    public static readonly ErrorText LinkNotFound = new("posts.link_not_found", "Link not found in the source.");

    /// <summary>Holds the text for a capture time that is not in UTC.</summary>
    public static readonly ErrorText CapturedAtNotUtc = new("posts.captured_at_not_utc", "CapturedAtUtc must use UTC.");

    /// <summary>Holds the text for a capture dated too far ahead of the store's clock.</summary>
    public static readonly ErrorText CapturedAtAhead = new("posts.captured_at_ahead",
        "CapturedAtUtc is more than {Minutes} minutes ahead of the store's clock.");

    /// <summary>Holds the text for an observation time that is not in UTC.</summary>
    public static readonly ErrorText ObservedAtNotUtc = new("posts.observed_at_not_utc", "ObservedAtUtc must use UTC.");

    /// <summary>Holds the text for an observation dated too far ahead of the store's clock.</summary>
    public static readonly ErrorText ObservedAtAhead = new("posts.observed_at_ahead",
        "ObservedAtUtc is more than {Minutes} minutes ahead of the store's clock.");

    /// <summary>Holds the text for a capture address that is not an absolute web address.</summary>
    public static readonly ErrorText UrlNotWeb = new("posts.url_not_web", "A capture requires absolute HTTP(S) URLs.");

    /// <summary>Holds the text for a key its index cannot hold.</summary>
    public static readonly ErrorText KeyTooLong = new("posts.key_too_long",
        "The key is too long for its index: keep it within {MaxBytes} bytes.");

    /// <summary>Holds the text for an observation whose reason the store does not take.</summary>
    public static readonly ErrorText ObservationReasonUnsupported = new("posts.observation_reason_unsupported",
        "The observation requires a supported reason.");

    /// <summary>Holds the text for a listing field with a fixed set of values that holds a number or several names.</summary>
    public static readonly ErrorText ListingValueCombined = new("posts.listing_value_combined",
        "A listing field with a fixed set of values takes one name, not a number or a comma-separated list.");

    /// <summary>Holds the text for a merge of a post into itself.</summary>
    public static readonly ErrorText MergeSamePost = new("post_merges.same_post", "A post cannot merge into itself.");

    /// <summary>Holds the text for a merge that names a post the store does not hold.</summary>
    public static readonly ErrorText MergePostsNotFound = new("post_merges.posts_not_found", "Both posts must exist.");

    /// <summary>Holds the text for a merge of a post that is already merged.</summary>
    public static readonly ErrorText MergePostMerged = new("post_merges.post_merged",
        "A merged post must be unmerged before another merge.");

    /// <summary>Holds the text for a merge while a merge of one of the posts is in effect.</summary>
    public static readonly ErrorText MergeOpen = new("post_merges.merge_open",
        "Undo the existing merge before changing either post's membership again.");

    /// <summary>Holds the text for an unknown merge.</summary>
    public static readonly ErrorText MergeNotFound = new("post_merges.not_found", "Merge not found.");
}
