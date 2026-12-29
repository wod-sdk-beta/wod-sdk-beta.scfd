using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Immo;

/// <summary>Holds why the Immo reader refuses a page.</summary>
internal static class ImmoTexts
{
    /// <summary>Holds the text for an address the reader does not read.</summary>
    internal static readonly ErrorText AddressRequired = ScfdErrorText.Of("immo_pages.address_required",
        en: "Use a public Immo Tashkent apartment catalog, complex catalog or complex page.",
        ru: "Нужен общедоступный адрес Immo: каталог квартир Ташкента, каталог комплексов или страница комплекса.",
        uz: "Immo saytining ochiq manzili kerak: Toshkent kvartiralari katalogi, majmualar katalogi yoki majmua sahifasi.");

    /// <summary>Holds the text for a redirect to another page.</summary>
    internal static readonly ErrorText Redirected = ScfdErrorText.Of("immo_pages.redirected",
        en: "Immo redirected to another catalog or complex page.",
        ru: "Сайт Immo перенаправил на другую страницу каталога или комплекса.",
        uz: "Immo sayti boshqa katalog yoki majmua sahifasiga yo'naltirdi.");

    /// <summary>Holds the text for a page without its state.</summary>
    internal static readonly ErrorText StateMissing = ScfdErrorText.Of("immo_pages.state_missing",
        en: "The Immo page carries no readable Nuxt state.",
        ru: "На странице Immo нет читаемых данных Nuxt.",
        uz: "Immo sahifasida o'qiladigan Nuxt ma'lumotlari yo'q.");

    /// <summary>Holds the text for a page of another address.</summary>
    internal static readonly ErrorText AddressNotRendered = ScfdErrorText.Of("immo_pages.address_not_rendered",
        en: "The Immo page did not render the requested address.",
        ru: "Страница Immo показала не тот адрес, который запрашивался.",
        uz: "Immo sahifasi so'ralgan manzilni ko'rsatmadi.");

    /// <summary>Holds the text for another page of the apartment catalog.</summary>
    internal static readonly ErrorText ApartmentPageOther = ScfdErrorText.Of("immo_pages.apartment_page_other",
        en: "The Immo apartment catalog did not return the requested page.",
        ru: "Каталог квартир Immo не вернул запрошенную страницу.",
        uz: "Immo kvartiralar katalogi so'ralgan sahifani qaytarmadi.");

    /// <summary>Holds the text for an apartment catalog page without ads.</summary>
    internal static readonly ErrorText ApartmentPageEmpty = ScfdErrorText.Of("immo_pages.apartment_page_empty",
        en: "The Immo apartment catalog page lists no Tashkent ads.",
        ru: "На странице каталога квартир Immo нет объявлений по Ташкенту.",
        uz: "Immo kvartiralar katalogi sahifasida Toshkent e'lonlari yo'q.");

    /// <summary>Holds the text for another page of the complex catalog.</summary>
    internal static readonly ErrorText ComplexPageOther = ScfdErrorText.Of("immo_pages.complex_page_other",
        en: "The Immo complex catalog did not return the requested page.",
        ru: "Каталог комплексов Immo не вернул запрошенную страницу.",
        uz: "Immo majmualar katalogi so'ralgan sahifani qaytarmadi.");

    /// <summary>Holds the text for a complex catalog page without complexes.</summary>
    internal static readonly ErrorText ComplexPageEmpty = ScfdErrorText.Of("immo_pages.complex_page_empty",
        en: "The Immo complex catalog page lists no Tashkent complexes.",
        ru: "На странице каталога комплексов Immo нет комплексов Ташкента.",
        uz: "Immo majmualar katalogi sahifasida Toshkent majmualari yo'q.");

    /// <summary>Holds the text for a page of another complex.</summary>
    internal static readonly ErrorText ComplexUnidentified = ScfdErrorText.Of("immo_pages.complex_unidentified",
        en: "The page did not identify the requested Immo complex.",
        ru: "Страница не подтвердила, что это запрошенный комплекс Immo.",
        uz: "Sahifa Immodagi so'ralgan majmua ekanini tasdiqlamadi.");

    /// <summary>Holds the text for a complex outside the city.</summary>
    internal static readonly ErrorText ComplexElsewhere = ScfdErrorText.Of("immo_pages.complex_elsewhere",
        en: "The Immo complex is not in Tashkent.",
        ru: "Комплекс Immo находится не в Ташкенте.",
        uz: "Immo majmuasi Toshkentda emas.");
}
