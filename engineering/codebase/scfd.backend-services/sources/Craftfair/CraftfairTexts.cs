using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;

/// <summary>Holds why the Craftfair reader refuses a page.</summary>
internal static class CraftfairTexts
{
    /// <summary>Holds the text for a document that is no public event page.</summary>
    internal static readonly ErrorText NotPublicHtml = ScfdErrorText.Of("craftfair_pages.not_public_html",
        en: "The document is not public Craftfair event HTML.",
        ru: "Это не общедоступная HTML-страница мероприятия Craftfair.",
        uz: "Bu Craftfair tadbirining ochiq HTML sahifasi emas.");

    /// <summary>Holds the text for a list without cards or its empty mark.</summary>
    internal static readonly ErrorText ListWithoutCards = ScfdErrorText.Of("craftfair_pages.list_without_cards",
        en: "The Craftfair events list exposed no event cards or explicit empty state.",
        ru: "В списке мероприятий Craftfair нет ни карточек, ни явной отметки, что он пуст.",
        uz: "Craftfair tadbirlari ro'yxatida kartochkalar ham, bo'shligi haqida aniq belgi ham yo'q.");

    /// <summary>Holds the text for an event page with a part missing.</summary>
    internal static readonly ErrorText DetailIncomplete = ScfdErrorText.Of("craftfair_pages.detail_incomplete",
        en: "The Craftfair event detail is missing its title or event panel.",
        ru: "На странице мероприятия Craftfair нет названия или блока мероприятия.",
        uz: "Craftfair tadbiri sahifasida nom yoki tadbir bloki yo'q.");
}
