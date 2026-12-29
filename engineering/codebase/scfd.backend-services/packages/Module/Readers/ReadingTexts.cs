using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Holds what the generic readers and their steps say about a page.</summary>
internal static class ReadingTexts
{
    /// <summary>Holds the text for a response no reader recognizes.</summary>
    internal static readonly ErrorText ReaderMissing = ScfdErrorText.Of("pages.response_unrecognized",
        en: "No reader recognized this response.",
        ru: "Ни один адаптер не распознал этот ответ.",
        uz: "Birorta adapter bu javobni tanimadi.");

    /// <summary>Holds the text for an answer that says nothing of a known link.</summary>
    internal static readonly ErrorText AvailabilityUnproven = ScfdErrorText.Of("links.availability_unproven",
        en: "The source response did not establish the known link's availability.",
        ru: "По ответу источника нельзя понять, доступна ли известная ссылка.",
        uz: "Manba javobidan ma'lum havola mavjudligini bilib bo'lmadi.");

    /// <summary>Holds the text for a page that needs a browser no host has.</summary>
    internal static readonly ErrorText RendererUnbound = ScfdErrorText.Of("pages.renderer_unbound",
        en: "The page exposes only a JavaScript shell; no renderer is bound.",
        ru: "Страница содержит только оболочку JavaScript, а браузер не подключён.",
        uz: "Sahifa faqat JavaScript qobig'idan iborat, brauzer esa ulanmagan.");

    /// <summary>Holds the text for a listing without a next page.</summary>
    internal static readonly ErrorText NoContinuation = ScfdErrorText.Of("pages.no_continuation",
        en: "No continuation pages.",
        ru: "Следующих страниц нет.",
        uz: "Keyingi sahifalar yo'q.");

    /// <summary>Holds the text for the next pages of a listing.</summary>
    internal static readonly ErrorText ContinuationFound = ScfdErrorText.Of("pages.continuation_found",
        en: "{count} continuation pages found.",
        ru: "{count, plural, one {Найдена # следующая страница} few {Найдены # следующие страницы} many {Найдено # следующих страниц} other {Найдено # следующей страницы}}.",
        uz: "{count} ta keyingi sahifa topildi.");

    /// <summary>Holds the text for a page without a sign of its availability.</summary>
    internal static readonly ErrorText AvailabilityMissing = ScfdErrorText.Of("links.availability_missing",
        en: "No availability evidence was found.",
        ru: "Признаков доступности не найдено.",
        uz: "Mavjudlik belgisi topilmadi.");

    /// <summary>Holds the text for a known link that leads elsewhere.</summary>
    internal static readonly ErrorText LinkRedirected = ScfdErrorText.Of("links.redirected",
        en: "The known link redirected to another page; its availability is unknown.",
        ru: "Известная ссылка перенаправила на другую страницу; её доступность неизвестна.",
        uz: "Ma'lum havola boshqa sahifaga yo'naltirdi; uning mavjudligi noma'lum.");

    /// <summary>Holds the text for a document that is not of its format.</summary>
    internal static readonly ErrorText DocumentInvalid = ScfdErrorText.Of("pages.document_invalid",
        en: "The document is not valid {format}.",
        ru: "Документ не соответствует формату {format}.",
        uz: "Hujjat {format} formatiga mos emas.");
}
