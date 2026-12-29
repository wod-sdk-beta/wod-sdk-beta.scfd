using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Text;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Holds what the read of one page says when it yields nothing.</summary>
public static class PageTexts
{
    private const int ReasonLimit = 300;

    /// <summary>Holds the text for a target that is no web address.</summary>
    public static readonly ErrorText AddressNotAbsolute = CollectionText.Of("pages.address_not_absolute",
        en: "The target is not an absolute HTTP URL.",
        ru: "Это не полный адрес HTTP.",
        uz: "Bu to'liq HTTP manzil emas.");

    /// <summary>Holds the text for a target outside the public routes.</summary>
    public static readonly ErrorText AddressOffRoute = CollectionText.Of("pages.address_off_route",
        en: "The target is outside the source's supported public routes.",
        ru: "Адрес не входит в поддерживаемые общедоступные разделы источника.",
        uz: "Manzil manbaning qo'llab-quvvatlanadigan ochiq sahifalariga kirmaydi.");

    /// <summary>Holds the text for a missing answer that names no item.</summary>
    public static readonly ErrorText MissingUnproven = CollectionText.Of("pages.missing_unproven",
        en: "The missing response did not establish the requested source identity.",
        ru: "Сайт ответил, что страницы нет, но по ответу не видно, что речь о запрошенной публикации.",
        uz: "Sayt sahifa yo'qligini bildirdi, lekin javobdan gap so'ralgan post haqida ekani ko'rinmaydi.");

    /// <summary>Holds the text for an answer without a document.</summary>
    public static readonly ErrorText DocumentMissing = CollectionText.Of("pages.document_missing",
        en: "The source answered without a document.",
        ru: "Источник ответил без документа.",
        uz: "Manba hujjatsiz javob berdi.");

    /// <summary>Holds the text for a page no reader understands.</summary>
    public static readonly ErrorText ReaderMissing = CollectionText.Of("pages.reader_missing",
        en: "No reader understood the response.",
        ru: "Ни один адаптер не распознал ответ.",
        uz: "Birorta adapter javobni tanimadi.");

    /// <summary>Holds the text for a rendered page that is still empty.</summary>
    public static readonly ErrorText RenderedEmpty = CollectionText.Of("pages.rendered_empty",
        en: "The rendered page still shows only a JavaScript shell.",
        ru: "Страница и после открытия в браузере содержит только оболочку JavaScript.",
        uz: "Sahifa brauzerda ochilgandan keyin ham faqat JavaScript qobig'idan iborat.");

    /// <summary>Holds the text for a page that needs a browser.</summary>
    public static readonly ErrorText RenderNeeded = CollectionText.Of("pages.render_needed",
        en: "The page exposes only a JavaScript shell; read it with a browser-rendered broker.",
        ru: "Страница содержит только оболочку JavaScript; прочитайте её через браузер.",
        uz: "Sahifa faqat JavaScript qobig'idan iborat; uni brauzer orqali o'qing.");

    /// <summary>Holds the text for a document that cannot be parsed.</summary>
    public static readonly ErrorText Unparsed = CollectionText.Of("pages.unparsed",
        en: "The source document could not be parsed.",
        ru: "Не удалось разобрать документ источника.",
        uz: "Manba hujjatini tahlil qilib bo'lmadi.");

    /// <summary>Holds the text for a document its reader refused, with the reason.</summary>
    public static readonly ErrorText UnparsedBecause = CollectionText.Of("pages.unparsed_because",
        en: "The source document could not be parsed: {reason}",
        ru: "Не удалось разобрать документ источника: {reason}",
        uz: "Manba hujjatini tahlil qilib bo'lmadi: {reason}");

    /// <summary>Holds the text for a document that is not the site's public page.</summary>
    public static readonly ErrorText PublicHtmlRequired = CollectionText.Of("pages.public_html_required",
        en: "Use public {site} HTML.",
        ru: "Нужна общедоступная HTML-страница сайта {site}.",
        uz: "{site} saytining ochiq HTML sahifasi kerak.");

    /// <summary>Holds the text for a site's access challenge.</summary>
    public static readonly ErrorText Challenged = CollectionText.Of("pages.challenged",
        en: "{site} returned an access challenge.",
        ru: "Сайт {site} запросил проверку на бота.",
        uz: "{site} sayti bot tekshiruvini so'radi.");

    /// <summary>Holds the text for an access challenge that left nothing to read.</summary>
    public static readonly ErrorText ChallengedWithoutEvidence = CollectionText.Of("pages.challenged_no_evidence",
        en: "{site} returned an access challenge; no listing evidence was extracted.",
        ru: "Сайт {site} запросил проверку на бота; сведения об объявлении не извлечены.",
        uz: "{site} sayti bot tekshiruvini so'radi; e'lon ma'lumotlari olinmadi.");

    /// <summary>Holds the text for a response that is no listing's page.</summary>
    public static readonly ErrorText DetailUnidentified = CollectionText.Of("pages.detail_unidentified",
        en: "The response did not identify a listing detail page.",
        ru: "Ответ не подтвердил, что это страница объявления.",
        uz: "Javob bu e'lon sahifasi ekanini tasdiqlamadi.");

    /// <summary>Holds the text for a catalog whose markup is not the known one.</summary>
    public static readonly ErrorText CatalogUnrecognized = CollectionText.Of("pages.catalog_unrecognized",
        en: "The catalog markup was not recognized; the search is not confirmed empty.",
        ru: "Разметка каталога не распознана; пустой результат поиска не подтверждён.",
        uz: "Katalog sahifasining tuzilishi tanilmadi; qidiruv natijasi bo'sh ekani tasdiqlanmadi.");

    /// <summary>Holds the text for a redirect to another ad or catalog page.</summary>
    public static readonly ErrorText AdOrCatalogRedirected = CollectionText.Of("pages.redirected_to_other_ad_or_catalog",
        en: "{site} redirected to another ad or catalog page.",
        ru: "Сайт {site} перенаправил на другое объявление или другую страницу каталога.",
        uz: "{site} sayti boshqa e'lon yoki katalog sahifasiga yo'naltirdi.");

    /// <summary>Holds the text for an address that is no apartment catalog or ad.</summary>
    public static readonly ErrorText ApartmentAddressRequired = CollectionText.Of("pages.apartment_address_required",
        en: "Use a public {site} Tashkent apartment catalog or ad page.",
        ru: "Нужна общедоступная страница сайта {site}: каталог квартир Ташкента или объявление.",
        uz: "{site} saytining ochiq sahifasi kerak: Toshkent kvartiralari katalogi yoki e'lon.");

    /// <summary>Holds the text for a page of another apartment catalog.</summary>
    public static readonly ErrorText ApartmentCatalogMismatch = CollectionText.Of("pages.apartment_catalog_mismatch",
        en: "The page is not the requested {site} Tashkent apartment catalog.",
        ru: "Это не тот каталог квартир Ташкента на сайте {site}, который запрашивался.",
        uz: "Bu {site} saytidagi so'ralgan Toshkent kvartiralari katalogi emas.");

    /// <summary>Holds the text for another page of a catalog than the asked one.</summary>
    public static readonly ErrorText CatalogPageOther = CollectionText.Of("pages.catalog_page_other",
        en: "The {site} catalog did not return the requested page.",
        ru: "Каталог сайта {site} не вернул запрошенную страницу.",
        uz: "{site} katalogi so'ralgan sahifani qaytarmadi.");

    /// <summary>Holds the text for a catalog page without ads.</summary>
    public static readonly ErrorText CatalogPageEmpty = CollectionText.Of("pages.catalog_page_empty",
        en: "The {site} catalog page lists no ads.",
        ru: "На странице каталога сайта {site} нет объявлений.",
        uz: "{site} katalogi sahifasida e'lonlar yo'q.");

    /// <summary>Holds the text for a page of another ad.</summary>
    public static readonly ErrorText AdUnidentified = CollectionText.Of("pages.ad_unidentified",
        en: "The page did not identify the requested {site} ad.",
        ru: "Страница не подтвердила, что это запрошенное объявление сайта {site}.",
        uz: "Sahifa bu {site} saytidagi so'ralgan e'lon ekanini tasdiqlamadi.");

    /// <summary>Holds the text for a listing answer that is no JSON.</summary>
    public static readonly ErrorText ListingJsonMissing = CollectionText.Of("pages.listing_json_missing",
        en: "{site} did not return listing JSON.",
        ru: "Сайт {site} не вернул объявления в формате JSON.",
        uz: "{site} sayti e'lonlarni JSON ko'rinishida qaytarmadi.");

    /// <summary>Says why a document could not be parsed, its reader's reason on one line within 300 characters.</summary>
    /// <param name="error">The reader's refusal, or null when it gave none.</param>
    public static LocalizableText ParseFailure(AppError? error)
    {
        string text = string.Join(' ', string.Concat((error?.Message ?? string.Empty).Select(character => char.IsControl(character) ? ' ' : character))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > ReasonLimit) text = TextExtensions.Cut(text, ReasonLimit).TrimEnd() + "…";
        if (text.Length == 0)
            return Unparsed.ToText();

        LocalizableText reason = LocalizableText.Of(error!);

        return UnparsedBecause.ToText([("reason", new LocalizableText(text, reason.Key, reason.Arguments))]);
    }
}
