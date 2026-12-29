using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;

/// <summary>Holds why the Afisha reader refuses a page.</summary>
internal static class AfishaTexts
{
    /// <summary>Holds the text for a document that is no public Russian page.</summary>
    internal static readonly ErrorText NotPublicHtml = ScfdErrorText.Of("afisha_pages.not_public_html",
        en: "The document is not public Russian Afisha HTML.",
        ru: "Это не общедоступная HTML-страница русской версии Afisha.",
        uz: "Bu Afisha ruscha nashrining ochiq HTML sahifasi emas.");

    /// <summary>Holds the text for a listing that links nothing.</summary>
    internal static readonly ErrorText ListingWithoutLinks = ScfdErrorText.Of("afisha_pages.listing_without_links",
        en: "The Afisha listing exposed no article or section link.",
        ru: "В списке Afisha нет ни одной ссылки на статью или раздел.",
        uz: "Afisha ro'yxatida maqola yoki bo'lim havolasi yo'q.");

    /// <summary>Holds the text for an article in another language.</summary>
    internal static readonly ErrorText ArticleLanguageOther = ScfdErrorText.Of("afisha_pages.article_language_other",
        en: "The Afisha article declares a different language.",
        ru: "В статье Afisha указан другой язык.",
        uz: "Afisha maqolasida boshqa til ko'rsatilgan.");

    /// <summary>Holds the text for an article without a title.</summary>
    internal static readonly ErrorText ArticleUntitled = ScfdErrorText.Of("afisha_pages.article_untitled",
        en: "The Afisha article has no readable title.",
        ru: "У статьи Afisha нет читаемого заголовка.",
        uz: "Afisha maqolasining o'qiladigan sarlavhasi yo'q.");
}
