using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;

/// <summary>Holds why the Telegram reader refuses a page.</summary>
internal static class TelegramTexts
{
    /// <summary>Holds the text for a document that is no channel preview.</summary>
    internal static readonly ErrorText NotChannelPreview = new("telegram_pages.not_channel_preview",
        "The document is not a public Telegram channel preview page.");

    /// <summary>Holds the text for a preview that is no HTML.</summary>
    internal static readonly ErrorText PreviewNotHtml = new("telegram_pages.preview_not_html",
        "The Telegram preview answered something other than HTML.");

    /// <summary>Holds the text for a page without a message history.</summary>
    internal static readonly ErrorText HistoryMissing = new("telegram_pages.history_missing",
        "The page has no Telegram message history: the channel's preview is off, or the page is not a channel.");
}
