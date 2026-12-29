using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Domtut;

/// <summary>Holds why the Domtut reader refuses a page.</summary>
internal static class DomtutTexts
{
    /// <summary>Holds the text for a listing that redirected elsewhere.</summary>
    internal static readonly ErrorText RedirectedFromDetail = ScfdErrorText.Of("domtut_pages.redirected_from_detail",
        en: "The requested listing redirected away from its detail page.",
        ru: "Запрошенное объявление перенаправило со своей страницы на другую.",
        uz: "So'ralgan e'lon o'z sahifasidan boshqasiga yo'naltirdi.");

    /// <summary>Holds the text for a listing the site says is unavailable.</summary>
    internal static readonly ErrorText ListingUnavailable = ScfdErrorText.Of("domtut_pages.listing_unavailable",
        en: "Domtut says the listing is unavailable.",
        ru: "Domtut сообщает, что объявление недоступно.",
        uz: "Domtut e'lon mavjud emasligini bildirmoqda.");

    /// <summary>Holds the text for a listing without a title.</summary>
    internal static readonly ErrorText ListingUntitled = ScfdErrorText.Of("domtut_pages.listing_untitled",
        en: "The listing has no identifiable title.",
        ru: "У объявления нет распознаваемого заголовка.",
        uz: "E'lonning aniqlab bo'ladigan sarlavhasi yo'q.");

    /// <summary>Holds the text for a catalog without listings or its empty mark.</summary>
    internal static readonly ErrorText CatalogWithoutListings = ScfdErrorText.Of("domtut_pages.catalog_without_listings",
        en: "The catalog exposed no recognizable listings or explicit empty state.",
        ru: "В каталоге нет ни распознаваемых объявлений, ни явной отметки, что он пуст.",
        uz: "Katalogda tanib bo'ladigan e'lonlar ham, bo'shligi haqida aniq belgi ham yo'q.");
}
