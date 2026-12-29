using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Realting;

/// <summary>Holds why the Realting reader refuses a page.</summary>
internal static class RealtingTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = ScfdErrorText.Of("realting_pages.address_required",
        en: "Use a public Realting Tashkent catalog page or a property page.",
        ru: "Нужна общедоступная страница Realting: каталог по Ташкенту или объект.",
        uz: "Realting saytining ochiq sahifasi kerak: Toshkent katalogi yoki obyekt sahifasi.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = ScfdErrorText.Of("realting_pages.redirected",
        en: "Realting redirected to another property or catalog page.",
        ru: "Сайт Realting перенаправил на другой объект или другую страницу каталога.",
        uz: "Realting sayti boshqa obyekt yoki katalog sahifasiga yo'naltirdi.");

    /// <summary>Holds the text for a catalog without property cards.</summary>
    internal static readonly ErrorText CatalogWithoutCards = ScfdErrorText.Of("realting_pages.catalog_without_cards",
        en: "The Realting catalog response contains no identifiable property cards.",
        ru: "В ответе каталога Realting нет распознаваемых карточек объектов.",
        uz: "Realting katalogi javobida aniqlab bo'ladigan obyekt kartochkalari yo'q.");

    /// <summary>Holds the text for a page of another property.</summary>
    internal static readonly ErrorText ListingUnidentified = ScfdErrorText.Of("realting_pages.listing_unidentified",
        en: "The page did not identify the requested Realting property listing.",
        ru: "Страница не подтвердила, что это запрошенное объявление Realting об объекте.",
        uz: "Sahifa Realtingdagi so'ralgan obyekt e'loni ekanini tasdiqlamadi.");

    /// <summary>Holds the text for a listing outside the city.</summary>
    internal static readonly ErrorText ListingElsewhere = ScfdErrorText.Of("realting_pages.listing_elsewhere",
        en: "The listing is not in the city of Tashkent.",
        ru: "Объект из объявления находится не в городе Ташкенте.",
        uz: "E'londagi obyekt Toshkent shahrida emas.");
}
