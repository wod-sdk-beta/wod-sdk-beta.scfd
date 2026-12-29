using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;

/// <summary>Holds why the Joymee reader refuses a page.</summary>
internal static class JoymeeTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = ScfdErrorText.Of("joymee_pages.address_required",
        en: "Use the public Joymee rental catalog or one of its listings.",
        ru: "Нужен общедоступный каталог аренды Joymee или одно из его объявлений.",
        uz: "Joymee ochiq ijara katalogi yoki undagi e'lonlardan biri kerak.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = ScfdErrorText.Of("joymee_pages.redirected",
        en: "Joymee redirected to another listing or page.",
        ru: "Сайт Joymee перенаправил на другое объявление или другую страницу.",
        uz: "Joymee sayti boshqa e'lon yoki sahifaga yo'naltirdi.");

    /// <summary>Holds the text for another page of the catalog.</summary>
    internal static readonly ErrorText CatalogPageUnidentified = ScfdErrorText.Of("joymee_pages.catalog_page_unidentified",
        en: "Joymee did not identify the requested catalog page.",
        ru: "Joymee не подтвердил, что это запрошенная страница каталога.",
        uz: "Joymee bu so'ralgan katalog sahifasi ekanini tasdiqlamadi.");

    /// <summary>Holds the text for results without ids.</summary>
    internal static readonly ErrorText ResultsWithoutIds = ScfdErrorText.Of("joymee_pages.results_without_ids",
        en: "Joymee returned listing results without IDs.",
        ru: "Joymee вернул объявления без идентификаторов.",
        uz: "Joymee e'lonlarni identifikatorsiz qaytardi.");

    /// <summary>Holds the text for another listing.</summary>
    internal static readonly ErrorText ListingUnidentified = ScfdErrorText.Of("joymee_pages.listing_unidentified",
        en: "Joymee did not identify the requested listing.",
        ru: "Joymee не подтвердил, что это запрошенное объявление.",
        uz: "Joymee bu so'ralgan e'lon ekanini tasdiqlamadi.");

    /// <summary>Holds the text for a listing without its basic facts.</summary>
    internal static readonly ErrorText ListingIncomplete = ScfdErrorText.Of("joymee_pages.listing_incomplete",
        en: "Joymee did not state the listing's status, deal type, property type and region.",
        ru: "Joymee не указал статус объявления, тип сделки, тип недвижимости и регион.",
        uz: "Joymee e'lonning holati, bitim turi, mulk turi va hududini ko'rsatmadi.");
}
