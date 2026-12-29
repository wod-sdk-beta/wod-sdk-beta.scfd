using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;

/// <summary>Holds the error texts of the pipeline settings the Telegram adapter refuses.</summary>
internal static class TelegramPipelineErrorTexts
{
    /// <summary>Holds the text for a scope other than the source's own channel preview.</summary>
    internal static readonly ErrorText ScopeUnsupported = ScfdErrorText.Of("pipelines.telegram_scope_unsupported",
        en: "Telegram pipelines read the source's own channel preview, {url}, without query overrides or path restriction.",
        ru: "Конвейер Telegram читает только открытую страницу канала своего источника, {url}, без параметров запроса и ограничения по пути.",
        uz: "Telegram konveyeri faqat o'z manbasi kanalining ochiq sahifasini ({url}) so'rov parametrlarisiz va yo'l cheklovisiz o'qiydi.");

    /// <summary>Holds the text for a page limit outside the preview's range.</summary>
    internal static readonly ErrorText PagesOutOfRange = ScfdErrorText.Of("pipelines.telegram_pages_out_of_range",
        en: "A Telegram preview run reads 1–{max} pages.",
        ru: "Число страниц Telegram за запуск должно быть от 1 до {max}.",
        uz: "Bir ishga tushirishdagi Telegram sahifalari soni 1 dan {max} gacha bo'lishi kerak.");

    /// <summary>Holds the text for a post limit outside the range.</summary>
    internal static readonly ErrorText ItemsOutOfRange = ScfdErrorText.Of("pipelines.telegram_items_out_of_range",
        en: "Telegram posts per run must be 1–{max}.",
        ru: "Число публикаций Telegram за запуск должно быть от 1 до {max}.",
        uz: "Bir ishga tushirishdagi Telegram postlari soni 1 dan {max} gacha bo'lishi kerak.");
}
