using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Anons;

/// <summary>Holds why the Anons reader refuses a page.</summary>
internal static class AnonsTexts
{
    /// <summary>Holds the text for a document that is no public page.</summary>
    internal static readonly ErrorText NotPublicHtml = ScfdErrorText.Of("anons_pages.not_public_html",
        en: "The document is not public ANONS HTML.",
        ru: "Это не общедоступная HTML-страница ANONS.",
        uz: "Bu ANONS saytining ochiq HTML sahifasi emas.");

    /// <summary>Holds the text for a listing that links nothing.</summary>
    internal static readonly ErrorText ListingWithoutLinks = ScfdErrorText.Of("anons_pages.listing_without_links",
        en: "The ANONS listing exposed no event or listing link.",
        ru: "В списке ANONS нет ни одной ссылки на мероприятие или другой список.",
        uz: "ANONS ro'yxatida tadbirga yoki boshqa ro'yxatga havola yo'q.");

    /// <summary>Holds the text for an event without a title.</summary>
    internal static readonly ErrorText EventUntitled = ScfdErrorText.Of("anons_pages.event_untitled",
        en: "The ANONS event has no readable title.",
        ru: "У мероприятия ANONS нет читаемого названия.",
        uz: "ANONS tadbirining o'qiladigan nomi yo'q.");
}
