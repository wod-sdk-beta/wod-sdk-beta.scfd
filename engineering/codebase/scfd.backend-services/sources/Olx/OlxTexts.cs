using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Holds why the Olx reader refuses a page.</summary>
internal static class OlxTexts
{
    /// <summary>Holds the text for an ad that redirected elsewhere.</summary>
    internal static readonly ErrorText AdRedirected = CollectionText.Of("olx_pages.ad_redirected",
        en: "The requested ad redirected away from its identity.",
        ru: "Запрошенное объявление перенаправило на другое.",
        uz: "So'ralgan e'lon boshqasiga yo'naltirdi.");

    /// <summary>Holds the text for an ad the site says is unavailable.</summary>
    internal static readonly ErrorText AdUnavailable = CollectionText.Of("olx_pages.ad_unavailable",
        en: "OLX says the ad is unavailable.",
        ru: "OLX сообщает, что объявление недоступно.",
        uz: "OLX e'lon mavjud emasligini bildirmoqda.");

    /// <summary>Holds the text for an ad without a title.</summary>
    internal static readonly ErrorText AdUntitled = CollectionText.Of("olx_pages.ad_untitled",
        en: "The ad has no identifiable title.",
        ru: "У объявления нет распознаваемого заголовка.",
        uz: "E'lonning aniqlab bo'ladigan sarlavhasi yo'q.");

    /// <summary>Holds the text for a catalog without ads or its empty mark.</summary>
    internal static readonly ErrorText CatalogWithoutAds = CollectionText.Of("olx_pages.catalog_without_ads",
        en: "The catalog exposed no recognizable ads or explicit empty state.",
        ru: "В каталоге нет ни распознаваемых объявлений, ни явной отметки, что он пуст.",
        uz: "Katalogda tanib bo'ladigan e'lonlar ham, bo'shligi haqida aniq belgi ham yo'q.");
}
