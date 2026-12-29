using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;

/// <summary>Holds why the Telegram reader refuses a page.</summary>
internal static class TelegramTexts
{
    /// <summary>Holds the text for a document that is no channel preview.</summary>
    internal static readonly ErrorText NotChannelPreview = ScfdErrorText.Of("telegram_pages.not_channel_preview",
        en: "The document is not a public Telegram channel preview page.",
        ru: "Это не открытая страница канала Telegram.",
        uz: "Bu Telegram kanalining ochiq sahifasi emas.");

    /// <summary>Holds the text for a preview that is no HTML.</summary>
    internal static readonly ErrorText PreviewNotHtml = ScfdErrorText.Of("telegram_pages.preview_not_html",
        en: "The Telegram preview answered something other than HTML.",
        ru: "Вместо HTML-страницы канала Telegram пришёл другой ответ.",
        uz: "Telegram kanalining HTML sahifasi o'rniga boshqa javob keldi.");

    /// <summary>Holds the text for a page without a message history.</summary>
    internal static readonly ErrorText HistoryMissing = ScfdErrorText.Of("telegram_pages.history_missing",
        en: "The page has no Telegram message history: the channel's preview is off, or the page is not a channel.",
        ru: "На странице нет истории сообщений Telegram: предпросмотр канала выключен или это не канал.",
        uz: "Sahifada Telegram xabarlari tarixi yo'q: kanalni oldindan ko'rish o'chirilgan yoki bu kanal emas.");
}
