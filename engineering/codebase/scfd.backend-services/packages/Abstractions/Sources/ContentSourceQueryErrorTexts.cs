using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the error texts of the reads of a source's posts.</summary>
public static class ContentSourceQueryErrorTexts
{
    /// <summary>Holds the text for a cursor that cannot be read.</summary>
    public static readonly ErrorText CursorInvalid = new("content_sources.cursor_invalid", "The cursor is invalid.");

    /// <summary>Holds the text for a cursor of another search, filter set or order.</summary>
    public static readonly ErrorText CursorMismatch = new("content_sources.cursor_mismatch",
        "The cursor belongs to a different query.");

    /// <summary>Holds the text for a post the source shows no processing of.</summary>
    public static readonly ErrorText ProcessedPostNotFound = new("content_sources.processed_post_not_found",
        "Source {contentSourceId} shows no processed post {postId}.");
}
