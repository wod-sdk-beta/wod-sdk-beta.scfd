using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Holds the error texts of Ocharo's setup, selector and catalog.</summary>
internal static class OcharoErrorTexts
{
    /// <summary>Holds the text for a selector reset that does not ask for the selector.</summary>
    internal static readonly ErrorText SelectorResetWithoutSelector = ScfdErrorText.Of("ocharo.selector_reset_without_selector",
        en: "A selector reset needs the selector: ask for both.",
        ru: "Для сброса выборки нужна сама выборка: запросите и то и другое.",
        uz: "Tanlamani tiklash uchun tanlamaning o'zi kerak: ikkalasini ham so'rang.");

    /// <summary>Holds the text for an Instagram cadence that names no publisher or comes with the schedules.</summary>
    internal static readonly ErrorText InstagramCadenceConflict = ScfdErrorText.Of("ocharo.instagram_cadence_conflict",
        en: "Select named publishers for Instagram checks and use the Instagram cadence alone.",
        ru: "Для проверок Instagram назовите издателей и задайте только частоту этих проверок, без расписаний.",
        uz: "Instagram tekshiruvlari uchun noshirlarni ko'rsating va jadvallarsiz, faqat shu tekshiruvlar oralig'ini belgilang.");

    /// <summary>Holds the text for a publisher selected twice.</summary>
    internal static readonly ErrorText PublisherRepeated = ScfdErrorText.Of("ocharo.publisher_repeated",
        en: "Select each publisher once.",
        ru: "Укажите каждого издателя один раз.",
        uz: "Har bir noshirni bir marta tanlang.");

    /// <summary>Holds the text for a publisher the registry does not hold.</summary>
    internal static readonly ErrorText PublisherUnknown = ScfdErrorText.Of("ocharo.publisher_unknown",
        en: "Select publisher IDs from the Ocharo content source registry.",
        ru: "Выбирайте идентификаторы издателей из реестра источников Ocharo.",
        uz: "Noshir identifikatorlarini Ocharo manbalar reyestridan tanlang.");

    /// <summary>Holds the text for selected publishers that no registered collector reads.</summary>
    internal static readonly ErrorText PublisherWithoutCollector = ScfdErrorText.Of("ocharo.publisher_without_collector",
        en: "No selected collector for {publishers}. Check the channel mode and provider options in the registry.",
        ru: "Для этих издателей не подключён адаптер: {publishers}. Проверьте режим канала и настройки провайдера в реестре.",
        uz: "{publishers} uchun adapter ulanmagan. Reyestrda kanal rejimi va provayder sozlamalarini tekshiring.");

    /// <summary>Holds the text for an Instagram channel without a public profile address.</summary>
    internal static readonly ErrorText InstagramSeedInvalid = ScfdErrorText.Of("ocharo.instagram_seed_invalid",
        en: "An Instagram registry channel needs a public publisher profile URL.",
        ru: "Каналу Instagram в реестре нужен адрес открытого профиля издателя.",
        uz: "Reyestrdagi Instagram kanaliga noshirning ochiq profili manzili kerak.");

    /// <summary>Holds the text for a Telegram channel without a preview address.</summary>
    internal static readonly ErrorText TelegramSeedInvalid = ScfdErrorText.Of("ocharo.telegram_seed_invalid",
        en: "A Telegram registry channel needs the public preview URL of one channel, {url}.",
        ru: "Каналу Telegram в реестре нужен адрес открытой страницы одного канала: {url}.",
        uz: "Reyestrdagi Telegram kanaliga bitta kanal ochiq sahifasining manzili kerak: {url}.");

    /// <summary>Holds the text for an existing source that reads under another robots posture.</summary>
    internal static readonly ErrorText SourcePostureDiffers = ScfdErrorText.Of("ocharo.source_posture_differs",
        en: "An existing content source has a different robots posture. Review it before applying this registry.",
        ru: "У имеющегося источника другие настройки robots.txt. Проверьте его перед применением реестра.",
        uz: "Mavjud manbaning robots.txt sozlamasi boshqacha. Reyestrni qo'llashdan oldin uni tekshiring.");

    /// <summary>Holds the text for an existing Ocharo pipeline that uses AI.</summary>
    internal static readonly ErrorText PipelineEnablesAi = ScfdErrorText.Of("ocharo.pipeline_enables_ai",
        en: "An existing Ocharo pipeline enables AI. Review it before using this registry.",
        ru: "В имеющемся конвейере Ocharo включён ИИ. Проверьте его перед использованием реестра.",
        uz: "Mavjud Ocharo konveyerida AI yoqilgan. Reyestrdan foydalanishdan oldin uni tekshiring.");

    /// <summary>Holds the text for a tenant setup has not created.</summary>
    internal static readonly ErrorText TenantMissing = ScfdErrorText.Of("ocharo.tenant_missing",
        en: "Tenant {slug} does not exist yet; run ocharo setup first.",
        ru: "Рабочего пространства «{slug}» ещё нет: сначала настройте Ocharo.",
        uz: "«{slug}» ish maydoni hali yo'q: avval Ocharoni sozlang.");

    /// <summary>Holds the text for a selector publisher the instance has not provisioned.</summary>
    internal static readonly ErrorText PublisherNotProvisioned = ScfdErrorText.Of("ocharo.publisher_not_provisioned",
        en: "Publisher {publisher} is not provisioned; run setup with --publisher {publisher}.",
        ru: "Издатель {publisher} не настроен: выполните настройку с --publisher {publisher}.",
        uz: "{publisher} noshiri sozlanmagan: --publisher {publisher} bilan sozlashni ishga tushiring.");

    /// <summary>Holds the text for a selector that follows a registry with no provisioned publisher.</summary>
    internal static readonly ErrorText NoPublisherProvisioned = ScfdErrorText.Of("ocharo.no_publisher_provisioned",
        en: "No registry publisher is provisioned; run setup.",
        ru: "Ни один издатель из реестра не настроен: выполните настройку.",
        uz: "Reyestrdagi birorta ham noshir sozlanmagan: sozlashni ishga tushiring.");

    /// <summary>Holds the text for an unknown catalog entry of an Ocharo publisher.</summary>
    internal static readonly ErrorText CatalogEntryNotFound = ScfdErrorText.Of("content_source_catalog.ocharo_entry_not_found",
        en: "No Ocharo catalog entry has the key '{key}'.",
        ru: "В каталоге Ocharo нет записи с ключом «{key}».",
        uz: "Ocharo katalogida «{key}» kalitli yozuv yo'q.");
}
