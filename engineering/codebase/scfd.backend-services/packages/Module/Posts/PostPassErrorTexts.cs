using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Holds the texts of the errors the AI passes over posts return.</summary>
internal static class PostPassErrorTexts
{
    /// <summary>Holds the text for a host without the shared AI runner.</summary>
    internal static readonly ErrorText AiRunnerMissing = new("processing.ai_runner_missing",
        "The shared AI runner is not composed in this host.");

    /// <summary>Holds the text for a post a pass cannot take: unknown, merged or purged.</summary>
    internal static readonly ErrorText PostNotCurrent = new("posts.not_current",
        "Post not found, or merged or purged.");

    /// <summary>Holds the text for a post of a source that refuses model processing.</summary>
    internal static readonly ErrorText ModelProcessingOff = new("posts.model_processing_off",
        "A source supplying the post's title or text has model processing off.");

    /// <summary>Holds the text for a post without a title or text to tag.</summary>
    internal static readonly ErrorText NothingToTag = new("posts.nothing_to_tag",
        "The post has no title or text to tag.");

    /// <summary>Holds the text for a post without a title or text to extract.</summary>
    internal static readonly ErrorText NothingToExtract = new("posts.nothing_to_extract",
        "The post has no title or text to extract.");

    /// <summary>Holds the text for an extraction of a post whose current content has no tags.</summary>
    internal static readonly ErrorText NotTagged = new("posts.not_tagged",
        "Tag the post first: its current title and text have no done post-tags answer.");

    /// <summary>Holds the text for an extraction of a post tagged as neither an event nor a listing.</summary>
    internal static readonly ErrorText NotEventOrListing = new("posts.not_event_or_listing",
        "The post's tags name neither an event nor a listing.");

    /// <summary>Holds the text for a backfill in a host that cannot extract.</summary>
    internal static readonly ErrorText ExtractionUnavailable = new("processing.extraction_unavailable",
        "Extraction needs the shared AI runner and a demand source in this host.");

    /// <summary>Holds the text for a report whose window has not started.</summary>
    internal static readonly ErrorText ReportStartsLate = new("posts.report_starts_late",
        "The report must start before now.");
}
