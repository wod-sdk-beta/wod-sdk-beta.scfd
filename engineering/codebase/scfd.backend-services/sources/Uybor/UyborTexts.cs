using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Uybor;

/// <summary>Holds why the Uybor reader refuses a page.</summary>
internal static class UyborTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = ScfdErrorText.Of("uybor_pages.address_required",
        en: "Use a public Uybor Tashkent apartment catalog page.",
        ru: "Нужна общедоступная страница каталога квартир Ташкента на Uybor.",
        uz: "Uybordagi Toshkent kvartiralari katalogining ochiq sahifasi kerak.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = ScfdErrorText.Of("uybor_pages.redirected",
        en: "Uybor redirected to another catalog page.",
        ru: "Сайт Uybor перенаправил на другую страницу каталога.",
        uz: "Uybor sayti boshqa katalog sahifasiga yo'naltirdi.");

    /// <summary>Holds the text for a response without a catalog page.</summary>
    internal static readonly ErrorText CatalogPageMissing = ScfdErrorText.Of("uybor_pages.catalog_page_missing",
        en: "Uybor did not return a catalog page.",
        ru: "Uybor не вернул страницу каталога.",
        uz: "Uybor katalog sahifasini qaytarmadi.");

    /// <summary>Holds the text for catalog items without ids.</summary>
    internal static readonly ErrorText ItemsWithoutIds = ScfdErrorText.Of("uybor_pages.items_without_ids",
        en: "Uybor returned catalog items without IDs.",
        ru: "Uybor вернул позиции каталога без идентификаторов.",
        uz: "Uybor katalog yozuvlarini identifikatorsiz qaytardi.");
}
