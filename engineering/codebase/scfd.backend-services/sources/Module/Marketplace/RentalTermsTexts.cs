using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Holds what the rental-terms processors refuse and say about their operations.</summary>
internal static class RentalTermsTexts
{
    /// <summary>Holds the text for a model route this host does not have.</summary>
    internal static readonly ErrorText ModelRouteUnavailable = ScfdErrorText.Of("rental_terms.model_route_unavailable",
        en: "The configured model route is unavailable.",
        ru: "Настроенный маршрут модели недоступен.",
        uz: "Sozlangan model yo'li mavjud emas.");

    /// <summary>Holds the text for a source whose declared model mode keeps models off.</summary>
    internal static readonly ErrorText ModelModeClosed = ScfdErrorText.Of("rental_terms.model_mode_closed",
        en: "Model processing is disabled for this source; its declared model mode opens it.",
        ru: "Для этого источника обработка моделью выключена; её включает режим обработки, объявленный для источника.",
        uz: "Bu manba uchun modelda qayta ishlash o'chirilgan; uni manba uchun e'lon qilingan qayta ishlash rejimi yoqadi.");

    /// <summary>Holds the text for a capture without a description.</summary>
    internal static readonly ErrorText DescriptionMissing = ScfdErrorText.Of("rental_terms.description_missing",
        en: "No description to process.",
        ru: "Описания для обработки нет.",
        uz: "Qayta ishlanadigan tavsif yo'q.");

    /// <summary>Holds the text for a saved capture without a description.</summary>
    internal static readonly ErrorText SavedDescriptionMissing = ScfdErrorText.Of("rental_terms.saved_description_missing",
        en: "No saved description to process.",
        ru: "Сохранённого описания для обработки нет.",
        uz: "Qayta ishlanadigan saqlangan tavsif yo'q.");

    /// <summary>Holds the text for an earlier answer that still holds.</summary>
    internal static readonly ErrorText AnswerReused = ScfdErrorText.Of("rental_terms.answer_reused",
        en: "Reused the answer to an earlier capture with the same description.",
        ru: "Взят ответ на более ранний снимок с тем же описанием.",
        uz: "Xuddi shu tavsifli oldingi nusxaga berilgan javob qayta ishlatildi.");

    /// <summary>Holds the text for a pinned prompt the registry does not hold.</summary>
    internal static readonly ErrorText PromptUnavailable = ScfdErrorText.Of("rental_terms.prompt_unavailable",
        en: "The exact rental-terms prompt and schema are unavailable.",
        ru: "Нужные промпт и схема для условий аренды недоступны.",
        uz: "Ijara shartlari uchun aynan kerakli prompt va sxema mavjud emas.");

    /// <summary>Holds the text for a call the spend limit left no room for.</summary>
    internal static readonly ErrorText NoRoomInTime = ScfdErrorText.Of("rental_terms.no_room_in_time",
        en: "The AI spend limit left no room for the call in time; the model was not asked.",
        ru: "В лимите расходов на ИИ вовремя не освободилось место для вызова; модель не вызывалась.",
        uz: "AI xarajatlari limitida chaqiruv uchun o'z vaqtida joy bo'shamadi; model chaqirilmadi.");

    /// <summary>Holds the text for a spend limit that holds the call back, its reason code in front.</summary>
    internal static readonly ErrorText BudgetExhausted = ScfdErrorText.Of("rental_terms.budget_exhausted",
        en: $"{ProcessingBudgetConstants.ExhaustedReason}: {{refusal}}",
        ru: $"{ProcessingBudgetConstants.ExhaustedReason}: {{refusal}}",
        uz: $"{ProcessingBudgetConstants.ExhaustedReason}: {{refusal}}");

    /// <summary>Holds the text for a run the AI module could not start.</summary>
    internal static readonly ErrorText PinnedModelUnavailable = ScfdErrorText.Of("rental_terms.pinned_model_unavailable",
        en: "The pinned rental-terms prompt or model is unavailable.",
        ru: "Закреплённый промпт или модель для условий аренды недоступны.",
        uz: "Ijara shartlari uchun belgilangan prompt yoki model mavjud emas.");

    /// <summary>Holds the text for a call that used another prompt or route.</summary>
    internal static readonly ErrorText InferenceUnpinned = ScfdErrorText.Of("rental_terms.inference_unpinned",
        en: "Inference metadata did not match the pinned prompt and route.",
        ru: "Сведения о вызове модели не совпали с закреплёнными промптом и маршрутом.",
        uz: "Model chaqiruvi ma'lumotlari belgilangan prompt va model yo'liga mos kelmadi.");

    /// <summary>Holds the text for a reading that is no OLX rental.</summary>
    internal static readonly ErrorText RentalReadingRequired = ScfdErrorText.Of("rental_terms.rental_reading_required",
        en: "The rental-terms processor requires an OLX rental reading.",
        ru: "Обработчику условий аренды нужно прочитанное объявление OLX об аренде.",
        uz: "Ijara shartlari qayta ishlovchisiga OLXdan o'qilgan ijara e'loni kerak.");

    /// <summary>Holds the text for a stage without a prompt version.</summary>
    internal static readonly ErrorText PromptVersionRequired = ScfdErrorText.Of("rental_terms.prompt_version_required",
        en: "Set a positive rental-terms prompt version.",
        ru: "Укажите версию промпта для условий аренды: целое число больше нуля.",
        uz: "Ijara shartlari uchun prompt versiyasini kiriting: noldan katta butun son.");

    /// <summary>Holds the text for a route that names no provider and model.</summary>
    internal static readonly ErrorText ModelRouteMalformed = ScfdErrorText.Of("rental_terms.model_route_malformed",
        en: "Use a rental-terms model route in provider/model format.",
        ru: "Укажите маршрут модели для условий аренды в формате provider/model.",
        uz: "Ijara shartlari uchun model yo'lini provider/model ko'rinishida kiriting.");

    /// <summary>Holds the text for a route the host does not offer for rental terms.</summary>
    internal static readonly ErrorText ModelRouteNotConfigured = ScfdErrorText.Of("rental_terms.model_route_not_configured",
        en: "Select a configured rental-terms model route.",
        ru: "Выберите настроенный маршрут модели для условий аренды.",
        uz: "Ijara shartlari uchun sozlangan model yo'lini tanlang.");

    /// <summary>Holds the text for a host without the AI runner or the prompt registry.</summary>
    internal static readonly ErrorText RunnerUnavailable = ScfdErrorText.Of("rental_terms.runner_unavailable",
        en: "The shared AI runner or prompt registry is unavailable for rental terms.",
        ru: "Общий сервис ИИ или реестр промптов недоступен для условий аренды.",
        uz: "Ijara shartlari uchun umumiy AI xizmati yoki promptlar reyestri mavjud emas.");

    /// <summary>Holds the text for an answer outside the schema.</summary>
    internal static readonly ErrorText AnswerOffSchema = ScfdErrorText.Of("rental_terms.answer_off_schema",
        en: "The model answer did not match the rental-terms schema.",
        ru: "Ответ модели не соответствует схеме условий аренды.",
        uz: "Model javobi ijara shartlari sxemasiga mos kelmadi.");

    /// <summary>Holds the text for a provider that refused the call.</summary>
    internal static readonly ErrorText ProviderRefused = ScfdErrorText.Of("rental_terms.provider_refused",
        en: "The provider refused rental-terms processing.",
        ru: "Провайдер отказался обрабатывать условия аренды.",
        uz: "Provayder ijara shartlarini qayta ishlashni rad etdi.");

    /// <summary>Holds the text for a provider that is not set up.</summary>
    internal static readonly ErrorText ProviderUnavailable = ScfdErrorText.Of("rental_terms.provider_unavailable",
        en: "The configured rental-terms provider is unavailable.",
        ru: "Настроенный провайдер для условий аренды недоступен.",
        uz: "Ijara shartlari uchun sozlangan provayder mavjud emas.");

    /// <summary>Holds the text for a provider that limited the call's rate.</summary>
    internal static readonly ErrorText ProviderRateLimited = ScfdErrorText.Of("rental_terms.provider_rate_limited",
        en: "The provider rate-limited rental-terms processing.",
        ru: "Провайдер ограничил частоту запросов на обработку условий аренды.",
        uz: "Provayder ijara shartlarini qayta ishlash so'rovlari sonini chekladi.");

    /// <summary>Holds the text for a model request that took too long.</summary>
    internal static readonly ErrorText ProviderTimedOut = ScfdErrorText.Of("rental_terms.model_timed_out",
        en: "The rental-terms model request timed out.",
        ru: "Время запроса к модели для условий аренды истекло.",
        uz: "Ijara shartlari bo'yicha modelga so'rov vaqti tugadi.");

    /// <summary>Holds the text for any other failure of the provider.</summary>
    internal static readonly ErrorText ProviderFailed = ScfdErrorText.Of("rental_terms.provider_failed",
        en: "The provider could not complete rental-terms processing.",
        ru: "Провайдер не смог завершить обработку условий аренды.",
        uz: "Provayder ijara shartlarini qayta ishlashni yakunlay olmadi.");

    /// <summary>Holds the text for a failure followed by the call it came from.</summary>
    internal static readonly ErrorText WithInference = ScfdErrorText.Of("rental_terms.with_inference",
        en: "{reason} AI inference {inference}.",
        ru: "{reason} Вызов модели: {inference}.",
        uz: "{reason} Model chaqiruvi: {inference}.");
}
