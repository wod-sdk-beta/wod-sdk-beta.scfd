using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Hata;

/// <summary>Holds why the Hata reader refuses a page.</summary>
internal static class HataTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = ScfdErrorText.Of("hata_pages.address_required",
        en: "Use the public HATA apartment rental catalog or a listing detail page.",
        ru: "Нужен общедоступный каталог аренды квартир HATA или страница объявления.",
        uz: "HATA kvartira ijarasining ochiq katalogi yoki e'lon sahifasi kerak.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = ScfdErrorText.Of("hata_pages.redirected",
        en: "HATA redirected to another listing or catalog page.",
        ru: "Сайт HATA перенаправил на другое объявление или другую страницу каталога.",
        uz: "HATA sayti boshqa e'lon yoki katalog sahifasiga yo'naltirdi.");

    /// <summary>Holds the text for a catalog without rental cards.</summary>
    internal static readonly ErrorText CatalogWithoutCards = ScfdErrorText.Of("hata_pages.catalog_without_cards",
        en: "The HATA catalog response contains no identifiable rental cards.",
        ru: "В ответе каталога HATA нет распознаваемых карточек аренды.",
        uz: "HATA katalogi javobida aniqlab bo'ladigan ijara kartochkalari yo'q.");

    /// <summary>Holds the text for a page of another apartment.</summary>
    internal static readonly ErrorText ListingUnidentified = ScfdErrorText.Of("hata_pages.listing_unidentified",
        en: "The detail did not identify the requested Tashkent rental apartment.",
        ru: "Страница не подтвердила, что это запрошенная квартира в аренду в Ташкенте.",
        uz: "Sahifa Toshkentdagi so'ralgan ijara kvartirasi ekanini tasdiqlamadi.");
}
