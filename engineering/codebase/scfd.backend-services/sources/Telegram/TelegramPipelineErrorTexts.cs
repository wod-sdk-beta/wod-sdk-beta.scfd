using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;

/// <summary>Holds the error texts of the pipeline settings the Telegram adapter refuses.</summary>
internal static class TelegramPipelineErrorTexts
{
    /// <summary>Holds the text for a scope other than the source's own channel preview.</summary>
    internal static readonly ErrorText ScopeUnsupported = new("pipelines.telegram_scope_unsupported",
        "Telegram pipelines read the source's own channel preview, {url}, without query overrides or path restriction.");

    /// <summary>Holds the text for a page limit outside the preview's range.</summary>
    internal static readonly ErrorText PagesOutOfRange = new("pipelines.telegram_pages_out_of_range",
        "A Telegram preview run reads 1–{max} pages.");

    /// <summary>Holds the text for a post limit outside the range.</summary>
    internal static readonly ErrorText ItemsOutOfRange = new("pipelines.telegram_items_out_of_range",
        "Telegram posts per run must be 1–{max}.");
}
