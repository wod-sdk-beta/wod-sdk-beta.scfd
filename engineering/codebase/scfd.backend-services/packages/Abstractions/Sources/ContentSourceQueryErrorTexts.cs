using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds the error texts of the reads of a source's posts.</summary>
public static class ContentSourceQueryErrorTexts
{
    /// <summary>Holds the text for a cursor that cannot be read.</summary>
    public static readonly ErrorText CursorInvalid = ScfdErrorText.Of("content_sources.cursor_invalid",
        en: "The cursor is invalid.",
        ru: "Курсор повреждён.",
        uz: "Kursor buzilgan.");

    /// <summary>Holds the text for a cursor of another search, filter set or order.</summary>
    public static readonly ErrorText CursorMismatch = ScfdErrorText.Of("content_sources.cursor_mismatch",
        en: "The cursor belongs to a different query.",
        ru: "Курсор относится к другому запросу.",
        uz: "Kursor boshqa so'rovga tegishli.");

    /// <summary>Holds the text for a post the source shows no processing of.</summary>
    public static readonly ErrorText ProcessedPostNotFound = ScfdErrorText.Of("content_sources.processed_post_not_found",
        en: "Source {contentSourceId} shows no processed post {postId}.",
        ru: "У источника {contentSourceId} нет обработанной публикации {postId}.",
        uz: "{contentSourceId} manbasida qayta ishlangan {postId} posti yo'q.");
}
