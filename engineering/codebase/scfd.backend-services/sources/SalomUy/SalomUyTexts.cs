using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;

/// <summary>Holds why the SalomUy reader refuses a page.</summary>
internal static class SalomUyTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = ScfdErrorText.Of("salomuy_pages.address_required",
        en: "Use a public SalomUy Tashkent resale catalog or apartment page.",
        ru: "Нужна общедоступная страница SalomUy: каталог вторичного жилья Ташкента или квартира.",
        uz: "SalomUy saytining ochiq sahifasi kerak: Toshkent ikkilamchi uy-joy katalogi yoki kvartira sahifasi.");

    /// <summary>Holds the text for a page that declares no canonical one.</summary>
    internal static readonly ErrorText CanonicalMissing = ScfdErrorText.Of("salomuy_pages.canonical_missing",
        en: "SalomUy did not declare a canonical page.",
        ru: "SalomUy не указал каноническую страницу.",
        uz: "SalomUy kanonik sahifani ko'rsatmadi.");

    /// <summary>Holds the text for another listing or catalog page.</summary>
    internal static readonly ErrorText PageOther = ScfdErrorText.Of("salomuy_pages.page_other",
        en: "SalomUy returned a different listing or catalog page.",
        ru: "SalomUy вернул другое объявление или другую страницу каталога.",
        uz: "SalomUy boshqa e'lon yoki katalog sahifasini qaytardi.");

    /// <summary>Holds the text for a response without a catalog.</summary>
    internal static readonly ErrorText CatalogMissing = ScfdErrorText.Of("salomuy_pages.catalog_missing",
        en: "SalomUy did not return a listing catalog.",
        ru: "SalomUy не вернул каталог объявлений.",
        uz: "SalomUy e'lonlar katalogini qaytarmadi.");

    /// <summary>Holds the text for a catalog without apartment links.</summary>
    internal static readonly ErrorText CatalogWithoutLinks = ScfdErrorText.Of("salomuy_pages.catalog_without_links",
        en: "SalomUy did not expose any recognizable apartment links.",
        ru: "SalomUy не показал ни одной распознаваемой ссылки на квартиру.",
        uz: "SalomUy birorta ham tanib bo'ladigan kvartira havolasini ko'rsatmadi.");

    /// <summary>Holds the text for a page that is no resale apartment.</summary>
    internal static readonly ErrorText ApartmentUnidentified = ScfdErrorText.Of("salomuy_pages.apartment_unidentified",
        en: "SalomUy did not identify a Tashkent resale apartment.",
        ru: "SalomUy не подтвердил, что это квартира на вторичном рынке Ташкента.",
        uz: "SalomUy bu Toshkentdagi ikkilamchi bozor kvartirasi ekanini tasdiqlamadi.");
}
