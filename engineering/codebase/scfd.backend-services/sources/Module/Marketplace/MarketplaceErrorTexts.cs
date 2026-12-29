using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Holds the error texts of marketplace setup, imports and the site catalog.</summary>
internal static class MarketplaceErrorTexts
{
    /// <summary>Holds the text for an unknown marketplace profile.</summary>
    internal static readonly ErrorText ProfileNotFound = ScfdErrorText.Of("marketplace.profile_not_found",
        en: "No marketplace profile {profile}.",
        ru: "Профиля площадки «{profile}» нет.",
        uz: "«{profile}» nomli maydoncha profili yo'q.");

    /// <summary>Holds the text for a setup that asks to issue and to rotate the key at once.</summary>
    internal static readonly ErrorText KeyActionConflict = ScfdErrorText.Of("marketplace.key_action_conflict",
        en: "Ask for issueKey or rotateKey, not both.",
        ru: "Выберите что-то одно: issueKey или rotateKey.",
        uz: "issueKey yoki rotateKey dan bittasini tanlang.");

    /// <summary>Holds the text for an unknown catalog entry of a marketplace site.</summary>
    internal static readonly ErrorText CatalogEntryNotFound = ScfdErrorText.Of("content_source_catalog.marketplace_entry_not_found",
        en: "No marketplace catalog entry has the key '{key}'.",
        ru: "В каталоге площадок нет записи с ключом «{key}».",
        uz: "Maydonchalar katalogida «{key}» kalitli yozuv yo'q.");

    /// <summary>Holds the text for a search that takes no imports.</summary>
    internal static readonly ErrorText ImportSearchNotFound = ScfdErrorText.Of("marketplace.import_search_not_found",
        en: "No marketplace import matches this search.",
        ru: "Для этого поиска импорт объявлений не настроен.",
        uz: "Bu qidiruv uchun e'lonlar importi sozlanmagan.");

    /// <summary>Holds the text for a listing address that is no HTTPS address on the search's marketplace.</summary>
    internal static readonly ErrorText ListingUrlOffSite = ScfdErrorText.Of("marketplace.listing_url_off_site",
        en: "Use an HTTPS listing URL on the selected marketplace.",
        ru: "Укажите HTTPS-адрес объявления на выбранной площадке.",
        uz: "Tanlangan maydonchadagi e'lonning HTTPS manzilini kiriting.");

    /// <summary>Holds the text for a BirBir address that does not name the listing's ID.</summary>
    internal static readonly ErrorText BirBirUrlMismatch = ScfdErrorText.Of("marketplace.birbir_url_mismatch",
        en: "Use the BirBir Tashkent apartment rental URL and its matching ad ID.",
        ru: "Укажите адрес объявления BirBir об аренде квартиры в Ташкенте и его же идентификатор.",
        uz: "BirBir saytidagi Toshkentda kvartira ijarasi e'lonining manzilini va shu e'lonning identifikatorini kiriting.");

    /// <summary>Holds the text for a Domtut address that is no listing.</summary>
    internal static readonly ErrorText DomtutUrlNotListing = ScfdErrorText.Of("marketplace.domtut_url_not_listing",
        en: "Use the original Domtut listing URL.",
        ru: "Укажите исходный адрес объявления Domtut.",
        uz: "Domtut e'lonining asl manzilini kiriting.");

    /// <summary>Holds the text for an image that is no HTTPS address on the search's marketplace.</summary>
    internal static readonly ErrorText ImageUrlOffSite = ScfdErrorText.Of("marketplace.image_url_off_site",
        en: "Use HTTPS image URLs hosted by the marketplace.",
        ru: "Укажите HTTPS-адреса изображений, размещённых на площадке.",
        uz: "Maydonchaning o'zida joylashgan rasmlarning HTTPS manzillarini kiriting.");

    /// <summary>Holds the text for an import into a profile that setup has not applied.</summary>
    internal static readonly ErrorText SetupMissing = ScfdErrorText.Of("marketplace.setup_missing",
        en: "Run marketplace setup before importing listings.",
        ru: "Сначала настройте площадку, а затем импортируйте объявления.",
        uz: "E'lonlarni import qilishdan oldin maydonchani sozlang.");

    /// <summary>Holds the text for an import whose subscription is not active.</summary>
    internal static readonly ErrorText SubscriptionInactive = ScfdErrorText.Of("marketplace.subscription_inactive",
        en: "Subscription {subscriptionId} of this search is not active.",
        ru: "Подписка {subscriptionId} этого поиска не активна.",
        uz: "Bu qidiruvning {subscriptionId} obunasi faol emas.");

    /// <summary>Holds the text for a source that takes no imports now.</summary>
    internal static readonly ErrorText SourceUnavailable = ScfdErrorText.Of("marketplace.source_unavailable",
        en: "The marketplace source is unavailable for imports.",
        ru: "Источник площадки сейчас недоступен для импорта.",
        uz: "Maydoncha manbasi hozir import uchun mavjud emas.");

    /// <summary>Holds the text for two model processing wishes that disagree.</summary>
    internal static readonly ErrorText AiModeConflict = ScfdErrorText.Of("marketplace.ai_mode_conflict",
        en: "allowAi means model processing auto; ask for one or the other.",
        ru: "allowAi и так означает обработку моделью в режиме auto; укажите что-то одно.",
        uz: "allowAi modelda qayta ishlashning auto rejimini bildiradi; ikkalasidan bittasini ko'rsating.");

    /// <summary>Holds the text for a profile without searches or with a repeated search key.</summary>
    internal static readonly ErrorText SearchesNotDistinct = ScfdErrorText.Of("marketplace.searches_not_distinct",
        en: "A marketplace profile needs one or more searches with distinct keys.",
        ru: "Профилю площадки нужен хотя бы один поиск, и ключи поисков не должны повторяться.",
        uz: "Maydoncha profiliga kamida bitta qidiruv kerak, qidiruv kalitlari esa takrorlanmasligi kerak.");

    /// <summary>Holds the text for a search address off its marketplace.</summary>
    internal static readonly ErrorText SearchUrlOffSite = ScfdErrorText.Of("marketplace.search_url_off_site",
        en: "Search {search} must be an https URL on {host}.",
        ru: "Адрес поиска {search} должен быть https-адресом на {host}.",
        uz: "{search} qidiruvining manzili {host} saytidagi https manzil bo'lishi kerak.");

    /// <summary>Holds the text for a site the profile has no registered search on.</summary>
    internal static readonly ErrorText SiteWithoutSearches = ScfdErrorText.Of("marketplace.site_without_searches",
        en: "The profile {profile} has no registered searches on the site {site}.",
        ru: "В профиле {profile} нет подключённых поисков на сайте {site}.",
        uz: "{profile} profilida {site} saytida ulangan qidiruv yo'q.");

    /// <summary>Holds the text for a search whose pipeline uses AI.</summary>
    internal static readonly ErrorText PipelineEnablesAi = ScfdErrorText.Of("marketplace.pipeline_enables_ai",
        en: "The existing {search} pipeline enables AI. Review it before applying this profile.",
        ru: "В конвейере поиска {search} включён ИИ. Проверьте его перед применением профиля.",
        uz: "{search} qidiruvining konveyerida AI yoqilgan. Profilni qo'llashdan oldin uni tekshiring.");

    /// <summary>Holds the text for a source with another AI or robots posture than the profile needs.</summary>
    internal static readonly ErrorText SourcePostureDiffers = ScfdErrorText.Of("marketplace.source_posture_differs",
        en: "The existing {site} content source has a different AI or robots posture. Review it before applying this profile.",
        ru: "У источника {site} другие настройки ИИ или robots.txt. Проверьте его перед применением профиля.",
        uz: "{site} manbasining AI yoki robots.txt sozlamalari boshqacha. Profilni qo'llashdan oldin uni tekshiring.");

    /// <summary>Holds the text for an import-only site whose source reads it instead.</summary>
    internal static readonly ErrorText SourceNotImport = ScfdErrorText.Of("marketplace.source_not_import",
        en: "The existing {site} content source is not the import source.",
        ru: "Имеющийся источник {site} — не источник импорта.",
        uz: "Mavjud {site} manbasi import manbasi emas.");

    /// <summary>Holds the text for a collected site whose source only takes imports.</summary>
    internal static readonly ErrorText SourceIsImport = ScfdErrorText.Of("marketplace.source_is_import",
        en: "The existing {site} content source is the import source.",
        ru: "Имеющийся источник {site} — это источник импорта.",
        uz: "Mavjud {site} manbasi import manbasidir.");

    /// <summary>Holds the text for a profile whose tenant setup has not created.</summary>
    internal static readonly ErrorText TenantMissing = ScfdErrorText.Of("marketplace.tenant_missing",
        en: "Tenant {slug} does not exist yet; run marketplace setup first.",
        ru: "Рабочего пространства «{slug}» ещё нет: сначала настройте площадку.",
        uz: "«{slug}» ish maydoni hali yo'q: avval maydonchani sozlang.");
}
