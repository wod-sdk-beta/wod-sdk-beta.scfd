using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Holds what the Instagram collection says about a run, a step and an operation.</summary>
internal static class InstagramTexts
{
    /// <summary>Holds the text for a request outside the pipeline's saved profile.</summary>
    internal static readonly ErrorText ProfileMismatch = ScfdErrorText.Of("instagram.profile_mismatch",
        en: "The request must match the publisher profile saved in this pipeline.",
        ru: "Запрос должен соответствовать профилю издателя, сохранённому в этом конвейере.",
        uz: "So'rov shu konveyerda saqlangan noshir profiliga mos bo'lishi kerak.");

    /// <summary>Holds the text for a saved post limit outside its bounds.</summary>
    internal static readonly ErrorText PostLimitInvalid = ScfdErrorText.Of("instagram.post_limit_invalid",
        en: "The saved Instagram pipeline has an invalid post limit.",
        ru: "У сохранённого конвейера Instagram неверный лимит публикаций.",
        uz: "Saqlangan Instagram konveyerida postlar limiti noto'g'ri.");

    /// <summary>Holds the text for a continuation that does not read.</summary>
    internal static readonly ErrorText ContinuationInvalid = ScfdErrorText.Of("instagram.continuation_invalid",
        en: "Invalid Instagram continuation state.",
        ru: "Место, с которого продолжить сбор Instagram, сохранено неверно.",
        uz: "Instagram yig'ishini davom ettirish nuqtasi noto'g'ri saqlangan.");

    /// <summary>Holds the text for a request the pace gate turned away.</summary>
    internal static readonly ErrorText RequestNotAdmitted = ScfdErrorText.Of("instagram.request_not_admitted",
        en: "The provider request gate did not admit this request.",
        ru: "Очередь запросов к провайдеру не пропустила этот запрос.",
        uz: "Provayderga so'rovlar navbati bu so'rovni o'tkazmadi.");

    /// <summary>Holds the text for a run that reached its post limit.</summary>
    internal static readonly ErrorText PostLimitReached = ScfdErrorText.Of("instagram.post_limit_reached",
        en: "Configured post limit reached; older posts were not scanned.",
        ru: "Достигнут заданный лимит публикаций; более старые не просмотрены.",
        uz: "Belgilangan postlar limitiga yetildi; eskiroq postlar ko'rib chiqilmadi.");

    /// <summary>Holds the text for a run that reached the page limit first.</summary>
    internal static readonly ErrorText PageLimitReached = ScfdErrorText.Of("instagram.page_limit_reached",
        en: "Provider page safety limit reached before the post budget; older posts were not scanned.",
        ru: "Защитный лимит страниц провайдера достигнут раньше лимита публикаций; более старые не просмотрены.",
        uz: "Postlar limitidan oldin provayder sahifalarining himoya limitiga yetildi; eskiroq postlar ko'rib chiqilmadi.");

    /// <summary>Holds the text for records that did not read.</summary>
    internal static readonly ErrorText RecordsSkipped = ScfdErrorText.Of("instagram.records_skipped",
        en: "Some malformed media records were skipped; review the source response.",
        ru: "Некоторые повреждённые записи пропущены; проверьте ответ источника.",
        uz: "Ayrim buzilgan yozuvlar o'tkazib yuborildi; manba javobini tekshiring.");

    /// <summary>Holds the text for a connection that is not configured.</summary>
    internal static readonly ErrorText NotConfigured = ScfdErrorText.Of("instagram.not_configured",
        en: "Configure the Scfd:Instagram endpoint, token, account ID, API version and request budget.",
        ru: "Задайте в Scfd:Instagram адрес, токен, идентификатор аккаунта, версию API и лимит запросов.",
        uz: "Scfd:Instagram bo'limida manzil, token, akkaunt identifikatori, API versiyasi va so'rovlar limitini sozlang.");

    /// <summary>Holds the text for a configured connection.</summary>
    internal static readonly ErrorText CredentialsAvailable = ScfdErrorText.Of("instagram.credentials_available",
        en: "Configured credentials are available.",
        ru: "Учётные данные настроены и доступны.",
        uz: "Hisob ma'lumotlari sozlangan va mavjud.");

    /// <summary>Holds the text for a saved publisher or page size the provider cannot serve.</summary>
    internal static readonly ErrorText RequestInvalid = ScfdErrorText.Of("instagram.request_invalid",
        en: "The saved Instagram pipeline needs a valid publisher and a page size from 1 to 50.",
        ru: "Сохранённому конвейеру Instagram нужны верный издатель и размер страницы от 1 до 50.",
        uz: "Saqlangan Instagram konveyeriga to'g'ri noshir va 1 dan 50 gacha bo'lgan sahifa hajmi kerak.");

    /// <summary>Holds the text for an app quota that paused the queue.</summary>
    internal static readonly ErrorText QuotaPaused = ScfdErrorText.Of("instagram.quota_paused",
        en: "Meta app quota reached {percent}%. Pausing queued requests for at least 5 minutes.",
        ru: "Квота приложения Meta израсходована на {percent}%. Запросы в очереди приостановлены не меньше чем на 5 минут.",
        uz: "Meta ilovasi kvotasining {percent}% qismi ishlatildi. Navbatdagi so'rovlar kamida 5 daqiqaga to'xtatib turiladi.");

    /// <summary>Holds the text for a provider's sentence followed by Meta's error code.</summary>
    internal static readonly ErrorText MetaErrorCode = ScfdErrorText.Of("instagram.meta_error_code",
        en: "{message} Meta error code {code}.",
        ru: "{message} Код ошибки Meta: {code}.",
        uz: "{message} Meta xato kodi: {code}.");
}
