using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;

/// <summary>Holds why the BirBir reader refuses a page.</summary>
internal static class BirBirTexts
{
    /// <summary>Holds the text for a response that is no HTML.</summary>
    internal static readonly ErrorText NotRentalHtml = ScfdErrorText.Of("birbir_pages.not_rental_html",
        en: "Expected an HTML response from a BirBir apartment rental page.",
        ru: "Ожидался HTML-ответ страницы аренды квартир BirBir.",
        uz: "BirBir kvartira ijarasi sahifasidan HTML javob kutilgan edi.");

    /// <summary>Holds the text for a response about another listing.</summary>
    internal static readonly ErrorText IdentityChanged = ScfdErrorText.Of("birbir_pages.identity_changed",
        en: "The response changed the requested listing's identity.",
        ru: "Ответ относится уже не к запрошенному объявлению.",
        uz: "Javob endi so'ralgan e'longa tegishli emas.");

    /// <summary>Holds the text for a catalog without its grid.</summary>
    internal static readonly ErrorText GridMissing = ScfdErrorText.Of("birbir_pages.grid_missing",
        en: "The BirBir catalog did not expose its listing grid.",
        ru: "В каталоге BirBir нет списка объявлений.",
        uz: "BirBir katalogida e'lonlar ro'yxati yo'q.");

    /// <summary>Holds the text for a catalog without rental links.</summary>
    internal static readonly ErrorText CatalogWithoutLinks = ScfdErrorText.Of("birbir_pages.catalog_without_links",
        en: "The catalog contained no recognizable BirBir apartment rental links.",
        ru: "В каталоге BirBir нет распознаваемых ссылок на аренду квартир.",
        uz: "Katalogda BirBir kvartira ijarasining tanib bo'ladigan havolalari yo'q.");

    /// <summary>Holds the text for a page of another listing.</summary>
    internal static readonly ErrorText ListingUnidentified = ScfdErrorText.Of("birbir_pages.listing_unidentified",
        en: "The page did not identify the requested BirBir apartment listing.",
        ru: "Страница не подтвердила, что это запрошенное объявление BirBir о квартире.",
        uz: "Sahifa BirBirdagi so'ralgan kvartira e'loni ekanini tasdiqlamadi.");
}
